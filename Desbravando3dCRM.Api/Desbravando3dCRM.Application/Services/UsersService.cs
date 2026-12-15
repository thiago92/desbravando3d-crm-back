using Desbravando3dCRM.Application.Auth;
using Desbravando3dCRM.Application.Users;
using Desbravando3dCRM.Domain.Interfaces;

namespace Desbravando3dCRM.Application.Services;

public sealed class UsersService(IUserRepository users)
{
    public async Task<IReadOnlyList<UserResponse>> ListAsync(CancellationToken cancellationToken = default)
    {
        var result = await users.ListAsync(cancellationToken);
        return result.Select(UserResponse.From).ToArray();
    }

    public async Task<UserResponse?> UpdateAsync(Guid id, UpdateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await users.GetByIdAsync(id, cancellationToken);
        if (user is null) return null;

        ArgumentNullException.ThrowIfNull(request);
        user.UpdateProfile(request.Name, request.Email, request.Permissions, DateTime.UtcNow);
        var other = await users.GetByEmailAsync(user.Email, cancellationToken);
        if (other is not null && other.Id != id)
            throw new ArgumentException("Este e-mail já está cadastrado.", nameof(request));

        await users.UpdateAsync(user, cancellationToken);
        return UserResponse.From(user);
    }
}
