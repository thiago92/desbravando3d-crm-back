using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Desbravando3dCRM.Application.Auth;
using Desbravando3dCRM.Domain.Entities;
using Microsoft.IdentityModel.Tokens;

namespace Desbravando3dCRM.Api.Auth;

public sealed class JwtTokenIssuer(IConfiguration configuration) : IAccessTokenIssuer
{
    public IssuedAccessToken Issue(User user)
    {
        var issuer = configuration["Jwt:Issuer"]
            ?? throw new InvalidOperationException("Jwt:Issuer não configurado.");
        var audience = configuration["Jwt:Audience"]
            ?? throw new InvalidOperationException("Jwt:Audience não configurado.");
        var signingKey = configuration["Jwt:SigningKey"]
            ?? throw new InvalidOperationException("Jwt:SigningKey não configurado.");
        var keyBytes = Encoding.UTF8.GetBytes(signingKey);
        if (keyBytes.Length < 32)
            throw new InvalidOperationException("Jwt:SigningKey precisa ter pelo menos 32 bytes.");

        var minutes = configuration.GetValue<int?>("Jwt:AccessTokenMinutes") ?? 480;
        if (minutes is < 1 or > 1440)
            throw new InvalidOperationException("Jwt:AccessTokenMinutes deve ser entre 1 e 1440.");

        var now = DateTime.UtcNow;
        var expires = now.AddMinutes(minutes);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new("name", user.Name),
            new("session_version", user.SessionVersion.ToString())
        };
        claims.AddRange(user.EffectivePermissions.Select(code => new Claim("permission", code)));

        var token = new JwtSecurityToken(issuer, audience, claims,
            notBefore: now, expires: expires,
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(keyBytes), SecurityAlgorithms.HmacSha256));

        return new IssuedAccessToken(new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
