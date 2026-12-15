using System.Data.Common;
using Dapper;
using Desbravando3dCRM.Domain.Entities;
using Desbravando3dCRM.Domain.Interfaces;
using Desbravando3dCRM.Infrastructure.Data;

namespace Desbravando3dCRM.Infrastructure.Repositories;

public sealed class UserRepository(MariaDbConnectionFactory connectionFactory)
    : DapperRepository(connectionFactory), IUserRepository
{
    private const string UserColumns = """
        SELECT id, name, email, password_hash AS PasswordHash,
               is_admin AS IsAdmin, is_active AS IsActive,
               session_version AS SessionVersion,
               created_at_utc AS CreatedAtUtc, updated_at_utc AS UpdatedAtUtc
        FROM crm_users
        """;

    public async Task<bool> AnyAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT EXISTS(SELECT 1 FROM crm_users)", cancellationToken: cancellationToken)) == 1;
    }

    public async Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<UserRow>(new CommandDefinition(
            UserColumns + " WHERE id = @Id", new { Id = id.ToString() }, cancellationToken: cancellationToken));
        return row is null ? null : await MaterializeAsync(connection, row, cancellationToken);
    }

    public async Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<UserRow>(new CommandDefinition(
            UserColumns + " WHERE email = @Email", new { Email = email }, cancellationToken: cancellationToken));
        return row is null ? null : await MaterializeAsync(connection, row, cancellationToken);
    }

    public async Task<IReadOnlyList<User>> ListAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        var rows = (await connection.QueryAsync<UserRow>(new CommandDefinition(
            UserColumns + " ORDER BY name, id", cancellationToken: cancellationToken))).ToArray();
        var permissions = (await connection.QueryAsync<PermissionRow>(new CommandDefinition(
            "SELECT user_id AS UserId, permission_code AS PermissionCode FROM crm_user_permissions",
            cancellationToken: cancellationToken)))
            .GroupBy(row => row.UserId)
            .ToDictionary(group => group.Key, group => group.Select(row => row.PermissionCode));

        return rows.Select(row => ToUser(row,
            permissions.TryGetValue(row.Id, out var codes) ? codes : [])).ToArray();
    }

    public async Task AddAsync(User user, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO crm_users (id, name, email, password_hash, is_admin, is_active,
                session_version, created_at_utc, updated_at_utc)
            VALUES (@Id, @Name, @Email, @PasswordHash, @IsAdmin, @IsActive,
                @SessionVersion, @CreatedAtUtc, @UpdatedAtUtc)
            """, ToParameters(user), transaction, cancellationToken: cancellationToken));

        await InsertPermissionsAsync(connection, transaction, user, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task UpdateAsync(User user, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var updated = await connection.ExecuteAsync(new CommandDefinition("""
            UPDATE crm_users SET name = @Name, email = @Email, password_hash = @PasswordHash,
                is_active = @IsActive, session_version = @SessionVersion,
                updated_at_utc = @UpdatedAtUtc
            WHERE id = @Id AND session_version = @PreviousSessionVersion
            """, new
            {
                Id = user.Id.ToString(), user.Name, user.Email, user.PasswordHash,
                user.IsActive, user.SessionVersion, user.UpdatedAtUtc,
                PreviousSessionVersion = user.SessionVersion - 1
            }, transaction, cancellationToken: cancellationToken));

        if (updated != 1)
            throw new InvalidOperationException("Usuário alterado por outra operação.");

        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM crm_user_permissions WHERE user_id = @UserId",
            new { UserId = user.Id.ToString() }, transaction, cancellationToken: cancellationToken));
        await InsertPermissionsAsync(connection, transaction, user, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task<User> MaterializeAsync(DbConnection connection, UserRow row,
        CancellationToken cancellationToken)
    {
        var permissions = await connection.QueryAsync<string>(new CommandDefinition(
            "SELECT permission_code FROM crm_user_permissions WHERE user_id = @UserId",
            new { UserId = row.Id }, cancellationToken: cancellationToken));
        return ToUser(row, permissions);
    }

    private static User ToUser(UserRow row, IEnumerable<string> permissions)
        => User.Restore(Guid.Parse(row.Id), row.Name, row.Email, row.PasswordHash,
            row.IsAdmin, row.IsActive, row.SessionVersion, row.CreatedAtUtc,
            row.UpdatedAtUtc, permissions);

    private static object ToParameters(User user) => new
    {
        Id = user.Id.ToString(), user.Name, user.Email, user.PasswordHash,
        user.IsAdmin, user.IsActive, user.SessionVersion,
        user.CreatedAtUtc, user.UpdatedAtUtc
    };

    private static async Task InsertPermissionsAsync(DbConnection connection, DbTransaction transaction,
        User user, CancellationToken cancellationToken)
    {
        foreach (var code in user.Permissions)
            await connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO crm_user_permissions (user_id, permission_code)
                VALUES (@UserId, @Code)
                """, new { UserId = user.Id.ToString(), Code = code }, transaction,
                cancellationToken: cancellationToken));
    }

    private sealed class UserRow
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? PasswordHash { get; set; }
        public bool IsAdmin { get; set; }
        public bool IsActive { get; set; }
        public int SessionVersion { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public DateTime UpdatedAtUtc { get; set; }
    }

    private sealed class PermissionRow
    {
        public string UserId { get; set; } = string.Empty;
        public string PermissionCode { get; set; } = string.Empty;
    }
}
