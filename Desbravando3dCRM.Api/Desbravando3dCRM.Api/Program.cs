using System.Text;
using System.Threading.RateLimiting;
using Desbravando3dCRM.Api.Auth;
using Desbravando3dCRM.Application.Auth;
using Desbravando3dCRM.Application.Services;
using Desbravando3dCRM.Domain.Authorization;
using Desbravando3dCRM.Domain.History;
using Desbravando3dCRM.Domain.Interfaces;
using Desbravando3dCRM.Infrastructure.Data;
using Desbravando3dCRM.Infrastructure.Email;
using Desbravando3dCRM.Infrastructure.Repositories;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
var allowedOrigins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddSingleton(_ => new MariaDbConnectionFactory(
    builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection não configurada.")));
builder.Services.AddSingleton<SqlMigrationRunner>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<IHistoryRepository, HistoryRepository>();
builder.Services.AddScoped<HistoryService>();
builder.Services.AddSingleton<IPasswordHasher, IdentityPasswordHasher>();
builder.Services.AddScoped<AdminBootstrapService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<UsersService>();
builder.Services.AddScoped<AccountLinksService>();
builder.Services.AddSingleton<IAccessTokenIssuer, JwtTokenIssuer>();
builder.Services.AddScoped<IAccountTokenRepository, AccountTokenRepository>();
builder.Services.AddSingleton<IAccountEmailSender>(_ => new SmtpAccountEmailSender(
    builder.Configuration["Smtp:Host"] ?? string.Empty,
    builder.Configuration.GetValue<int>("Smtp:Port"),
    builder.Configuration["Smtp:User"] ?? string.Empty,
    builder.Configuration["Smtp:Password"]));
builder.Services.AddSingleton<IAccountLinkBuilder>(_ => new FrontendAccountLinkBuilder(
    builder.Configuration["AuthLinks:FrontendBaseUrl"]));

var bootstrapOnly = args.Contains("--bootstrap-admin", StringComparer.Ordinal);
var smtpTestOnly = args.Contains("--test-smtp", StringComparer.Ordinal);
var migrateOnly = args.Contains("--migrate", StringComparer.Ordinal);
if (new[] { bootstrapOnly, smtpTestOnly, migrateOnly }.Count(value => value) > 1)
    throw new InvalidOperationException("Use apenas um comando: --migrate, --bootstrap-admin ou --test-smtp.");
var signingKey = builder.Configuration["Jwt:SigningKey"];
if (!bootstrapOnly && !smtpTestOnly && !migrateOnly &&
    (string.IsNullOrWhiteSpace(signingKey) || Encoding.UTF8.GetByteCount(signingKey) < 32))
    throw new InvalidOperationException("Configure Jwt:SigningKey com pelo menos 32 bytes.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(signingKey ?? new string('0', 32))),
            ClockSkew = TimeSpan.Zero
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var subject = context.Principal?.FindFirst("sub")?.Value;
                var version = context.Principal?.FindFirst("session_version")?.Value;
                if (!Guid.TryParse(subject, out var id) || !int.TryParse(version, out var sessionVersion))
                {
                    context.Fail("Token inválido.");
                    return;
                }

                var users = context.HttpContext.RequestServices.GetRequiredService<IUserRepository>();
                var user = await users.GetByIdAsync(id, context.HttpContext.RequestAborted);
                if (user is null || !user.IsActive || user.CompanyId == Guid.Empty || user.SessionVersion != sessionVersion)
                {
                    context.Fail("Sessão revogada.");
                    return;
                }

                context.HttpContext.RequestServices.GetRequiredService<CurrentUser>().Value = user;
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser().Build();

    foreach (var permission in PermissionCatalog.All)
        options.AddPolicy(permission, policy =>
            policy.RequireAuthenticatedUser().RequireClaim("permission", permission));
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
    options.AddPolicy("account-link", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 3,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
});

var app = builder.Build();

if (migrateOnly)
{
    var count = await app.Services.GetRequiredService<SqlMigrationRunner>()
        .ApplyAsync(Path.Combine(AppContext.BaseDirectory, "database"));
    Console.WriteLine(count == 0 ? "Banco já está atualizado." : $"{count} migration(s) aplicada(s).");
    return;
}

if (smtpTestOnly)
{
    var recipient = builder.Configuration["Smtp:User"]
        ?? throw new InvalidOperationException("Smtp:User não configurado.");
    var sender = app.Services.GetRequiredService<IAccountEmailSender>();
    if (!sender.IsConfigured)
        throw new InvalidOperationException("Configure Smtp:Password antes do teste SMTP.");

    await sender.SendAsync(recipient, "Teste SMTP do CRM Desbravando3D",
        "Esta mensagem confirma a conexão SMTP do CRM com a caixa de envio.");
    Console.WriteLine("Mensagem de teste enviada para a caixa configurada.");
    return;
}

if (bootstrapOnly)
{
    var name = builder.Configuration["BootstrapAdmin:Name"]
        ?? throw new InvalidOperationException("BootstrapAdmin:Name não configurado.");
    var email = builder.Configuration["BootstrapAdmin:Email"]
        ?? throw new InvalidOperationException("BootstrapAdmin:Email não configurado.");
    var password = builder.Configuration["BootstrapAdmin:Password"]
        ?? throw new InvalidOperationException("BootstrapAdmin:Password não configurado.");

    using var scope = app.Services.CreateScope();
    var created = await scope.ServiceProvider.GetRequiredService<AdminBootstrapService>()
        .CreateFirstAdminAsync(name, email, password);
    Console.WriteLine(created ? "Administrador inicial criado." : "Já existem usuários; bootstrap ignorado.");
    return;
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.UseHttpsRedirection();

app.UseRouting();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
