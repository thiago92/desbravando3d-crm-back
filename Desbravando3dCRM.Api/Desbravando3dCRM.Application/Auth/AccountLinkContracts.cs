using Desbravando3dCRM.Domain.Entities;

namespace Desbravando3dCRM.Application.Auth;

public static class AccountTokenPurpose
{
    public const string Invite = "invite";
    public const string Reset = "reset";
}

public sealed record ForgotPasswordRequest(string Email);
public sealed record SetPasswordRequest(string Token, string Password);
public sealed record InviteUserRequest(string Name, string Email,
    IReadOnlyList<string> Permissions, bool IsAdmin = false);

public interface IAccountTokenRepository
{
    Task CreateAsync(Guid userId, int sessionVersion, string purpose, string tokenHash, DateTime expiresAtUtc,
        CancellationToken cancellationToken = default);
    Task<User?> FindUserAsync(string purpose, string tokenHash, DateTime nowUtc,
        CancellationToken cancellationToken = default);
    Task<bool> ConsumeAndSetPasswordAsync(string purpose, string tokenHash, User user,
        DateTime nowUtc, CancellationToken cancellationToken = default);
}

public interface IAccountEmailSender
{
    bool IsConfigured { get; }
    Task SendAsync(string to, string subject, string body,
        CancellationToken cancellationToken = default);
}

public interface IAccountLinkBuilder
{
    bool IsConfigured { get; }
    string BuildPasswordLink(string token);
}

public sealed class EmailDeliveryException(Guid userId, Exception innerException)
    : Exception("Falha ao enviar e-mail.", innerException)
{
    public Guid UserId { get; } = userId;
}
