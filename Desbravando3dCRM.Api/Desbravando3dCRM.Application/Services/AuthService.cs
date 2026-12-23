using Desbravando3dCRM.Application.Auth;
using Desbravando3dCRM.Domain.Interfaces;

namespace Desbravando3dCRM.Application.Services;

public sealed class AuthService(IUserRepository userRepository, IPasswordHasher passwords,
    IAccessTokenIssuer tokens)
{
    public async Task<LoginResponse?> LoginAsync(LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrEmpty(request.Password))
            return null;

        var user = await userRepository.GetByEmailAsync(request.Email.Trim().ToLowerInvariant(), cancellationToken);
        if (user is null || !user.IsActive || !passwords.Verify(user, request.Password))
            return null;

        var issued = tokens.Issue(user);
        return new LoginResponse(issued.Value, issued.ExpiresAtUtc, UserResponse.From(user));
    }

    public async Task<UserResponse?> GetCurrentUserAsync(Guid id,
        CancellationToken cancellationToken = default)
    {
        var user = await userRepository.GetByIdAsync(id, cancellationToken);
        return user is { IsActive: true } ? UserResponse.From(user) : null;
    }

    public async Task LogoutAllSessionsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var user = await userRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new InvalidOperationException("Usuário não encontrado.");
        user.InvalidateSessions(DateTime.UtcNow);
        await userRepository.InvalidateSessionsAsync(user, cancellationToken);
    }
}
