using Dapper;
using Desbravando3dCRM.Application.Auth;
using Desbravando3dCRM.Domain.Entities;
using Desbravando3dCRM.Domain.Interfaces;
using Desbravando3dCRM.Infrastructure.Data;

namespace Desbravando3dCRM.Infrastructure.Repositories;

public sealed class AccountTokenRepository(
    MariaDbConnectionFactory connectionFactory, IUserRepository userRepository)
    : DapperRepository(connectionFactory), IAccountTokenRepository
{
    public async Task CreateAsync(Guid userId, int sessionVersion, string purpose, string tokenHash,
        DateTime expiresAtUtc, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var now = DateTime.UtcNow;

        await connection.ExecuteAsync(new CommandDefinition("""
            UPDATE crm_auth_action_tokens SET used_at_utc = @Now
            WHERE user_id = @UserId AND purpose = @Purpose AND used_at_utc IS NULL
            """, new { Now = now, UserId = userId.ToString(), Purpose = purpose },
            transaction, cancellationToken: cancellationToken));

        await connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO crm_auth_action_tokens
                (id, user_id, purpose, session_version, token_hash, expires_at_utc, created_at_utc)
            VALUES (@Id, @UserId, @Purpose, @SessionVersion, @TokenHash, @ExpiresAtUtc, @CreatedAtUtc)
            """, new
            {
                Id = Guid.NewGuid().ToString(), UserId = userId.ToString(),
                Purpose = purpose, SessionVersion = sessionVersion, TokenHash = tokenHash,
                ExpiresAtUtc = expiresAtUtc, CreatedAtUtc = now
            }, transaction, cancellationToken: cancellationToken));

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<User?> FindUserAsync(string purpose, string tokenHash, DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        var id = await connection.QuerySingleOrDefaultAsync<string>(new CommandDefinition("""
            SELECT t.user_id FROM crm_auth_action_tokens t
            INNER JOIN crm_users u ON u.id = t.user_id
            WHERE t.token_hash = @TokenHash AND t.purpose = @Purpose
              AND t.used_at_utc IS NULL AND t.expires_at_utc > @NowUtc
              AND t.session_version = u.session_version
            """, new { TokenHash = tokenHash, Purpose = purpose, NowUtc = nowUtc },
            cancellationToken: cancellationToken));
        return Guid.TryParse(id, out var userId)
            ? await userRepository.GetByIdAsync(userId, cancellationToken)
            : null;
    }

    public async Task<bool> ConsumeAndSetPasswordAsync(string purpose, string tokenHash,
        User user, DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var tokenUserId = await connection.QuerySingleOrDefaultAsync<string>(new CommandDefinition("""
            SELECT t.user_id FROM crm_auth_action_tokens t
            INNER JOIN crm_users u ON u.id = t.user_id
            WHERE t.token_hash = @TokenHash AND t.purpose = @Purpose
              AND t.used_at_utc IS NULL AND t.expires_at_utc > @NowUtc
              AND t.session_version = u.session_version
            FOR UPDATE
            """, new { TokenHash = tokenHash, Purpose = purpose, NowUtc = nowUtc },
            transaction, cancellationToken: cancellationToken));

        if (!string.Equals(tokenUserId, user.Id.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        var updated = await connection.ExecuteAsync(new CommandDefinition("""
            UPDATE crm_users SET password_hash = @PasswordHash,
                session_version = @SessionVersion, updated_at_utc = @NowUtc
            WHERE id = @UserId AND session_version = @PreviousSessionVersion
            """, new
            {
                user.PasswordHash, user.SessionVersion, NowUtc = nowUtc,
                UserId = user.Id.ToString(), PreviousSessionVersion = user.SessionVersion - 1
            }, transaction, cancellationToken: cancellationToken));
        if (updated != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        await connection.ExecuteAsync(new CommandDefinition("""
            UPDATE crm_auth_action_tokens SET used_at_utc = @NowUtc
            WHERE user_id = @UserId AND used_at_utc IS NULL
            """, new { NowUtc = nowUtc, UserId = user.Id.ToString() },
            transaction, cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
