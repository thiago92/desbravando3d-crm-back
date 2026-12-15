using Desbravando3dCRM.Domain.Entities;

namespace Desbravando3dCRM.Application.Auth;

public sealed record LoginRequest(string Email, string Password);

public sealed record UserResponse(Guid Id, string Name, string Email, bool IsAdmin,
    IReadOnlyList<string> Permissions)
{
    public static UserResponse From(User user) =>
        new(user.Id, user.Name, user.Email, user.IsAdmin, user.EffectivePermissions);
}

public sealed record LoginResponse(string AccessToken, DateTime ExpiresAtUtc, UserResponse User);

public sealed record IssuedAccessToken(string Value, DateTime ExpiresAtUtc);

public interface IAccessTokenIssuer
{
    IssuedAccessToken Issue(User user);
}
