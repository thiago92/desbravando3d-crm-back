using Dapper;
using Desbravando3dCRM.Application.Services;
using Desbravando3dCRM.Domain.Entities;
using Desbravando3dCRM.Infrastructure.Data;
using Desbravando3dCRM.Infrastructure.Repositories;
using MySqlConnector;

namespace Desbravando3dCRM.Tests;

public sealed class HistoryMariaDbTests
{
    private const string ConnectionVariable = "CRM_HISTORY_TEST_CONNECTION";

    private sealed class MariaDbFactAttribute : FactAttribute
    {
        public MariaDbFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
                Skip = $"Defina {ConnectionVariable} para uma base vazia e descartável.";
        }
    }

    [MariaDbFact]
    public async Task MigratesAndIsolatesHistoryAndRollsBackFailedAudit()
    {
        var factory = new MariaDbConnectionFactory(Environment.GetEnvironmentVariable(ConnectionVariable)!);
        await using var db = factory.CreateConnection();
        await db.OpenAsync();
        Assert.Equal(0, await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = DATABASE()"));

        var directory = Path.Combine(AppContext.BaseDirectory, "database");
        var runner = new SqlMigrationRunner(factory);
        Assert.Equal(3, await runner.ApplyAsync(directory));
        Assert.Equal(0, await runner.ApplyAsync(directory));

        var users = new UserRepository(factory);
        var history = new HistoryService(new HistoryRepository(factory));
        var admin = User.CreateAdmin("Ana", "ana@example.org", DateTime.UtcNow);
        var other = User.CreateAdmin("Bia", "bia@example.org", DateTime.UtcNow);
        await users.AddAsync(admin, admin);
        await users.AddAsync(other, other);
        var user = User.Invite(admin.CompanyId, "Leo", "leo@example.org", ["orders:view"], DateTime.UtcNow);
        await users.AddAsync(user, admin);
        Assert.Equal(2, (await users.ListAsync(admin.CompanyId)).Count);
        Assert.Null(await users.GetCompanyUserAsync(other.CompanyId, user.Id));
        var service = new UsersService(users);
        var edit = new Application.Users.UpdateUserRequest("Leonardo", user.Email, ["orders:manage"]);
        Assert.Null(await service.UpdateAsync(other, user.Id, edit));
        await service.UpdateAsync(admin, user.Id, edit);
        await service.UpdateAsync(admin, user.Id, edit);
        var result = await history.ListAsync(admin, "users", "user", user.Id.ToString(), 1, 10);
        Assert.Equal(2, result.Total);
        Assert.Equal("Ana", result.Events[0].Actor);
        Assert.Equal(DateTimeKind.Utc, result.Events[0].OccurredAt.Kind);
        Assert.Contains(result.Events[0].Changes, c => c.Field == "Nome" && c.Before == "Leo" && c.After == "Leonardo");
        Assert.Equal(3, (await history.ListAsync(admin, "users", null, null, 1, 10)).Total);
        Assert.Empty((await history.ListAsync(other, "users", "user", user.Id.ToString(), 1, 10)).Events);

        async Task Insert(User actor, string type, string reference, string summary) =>
            await db.ExecuteAsync("""
                INSERT INTO crm_logs (empresa_id, area, tipo_referencia, id_referencia, autor_id,
                    autor_nome, occurred_at_utc, summary, changes_json)
                VALUES (@Company, 'supplies', @Type, @Reference, @Author, @Name,
                    '2026-01-01 10:00:00', @Summary, '[]')
                """, new
                {
                    Company = actor.CompanyId.ToString(), Author = actor.Id.ToString(), actor.Name,
                    Type = type, Reference = reference, Summary = summary
                });

        for (var i = 1; i <= 12; i++) await Insert(admin, "filament", "A", i.ToString());
        await Insert(other, "filament", "A", "Outra empresa");
        await Insert(admin, "unit-supply", "A", "Outro tipo");
        await Insert(admin, "filament", "a", "Outro registro");
        var first = await history.ListAsync(admin, "supplies", "filament", "A", 1, 10);
        Assert.Equal(12, first.Total);
        Assert.Equal(10, first.Events.Count);
        Assert.Equal("12", first.Events[0].Summary);
        var second = await history.ListAsync(admin, "supplies", "filament", "A", 2, 10);
        Assert.Equal(new[] { "2", "1" }, second.Events.Select(e => e.Summary));
        Assert.Equal(14, (await history.ListAsync(admin, "supplies", null, null, 1, 20)).Total);
        Assert.Equal(1, (await history.ListAsync(other, "supplies", null, null, 1, 20)).Total);

        await Assert.ThrowsAsync<MySqlException>(() => db.ExecuteAsync("UPDATE crm_logs SET summary = 'x' WHERE id = 1"));
        await Assert.ThrowsAsync<MySqlException>(() => db.ExecuteAsync("DELETE FROM crm_logs WHERE id = 1"));
        var missingAuthor = User.InviteAdmin(admin.CompanyId, "Ausente", "missing@example.org", DateTime.UtcNow);
        await Assert.ThrowsAsync<MySqlException>(() => service.UpdateAsync(missingAuthor, user.Id,
            edit with { Name = "Reverter", Permissions = ["pricing:view"] }));
        var restored = await users.GetByIdAsync(user.Id);
        Assert.Equal("Leonardo", restored!.Name);
        Assert.Contains("orders:manage", restored.Permissions);
    }
}
