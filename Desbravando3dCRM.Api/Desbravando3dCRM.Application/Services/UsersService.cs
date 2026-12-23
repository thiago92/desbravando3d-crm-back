using Desbravando3dCRM.Application.Auth;
using Desbravando3dCRM.Application.Users;
using Desbravando3dCRM.Domain.Entities;
using Desbravando3dCRM.Domain.History;
using Desbravando3dCRM.Domain.Interfaces;

namespace Desbravando3dCRM.Application.Services;

public sealed class UsersService(IUserRepository userRepository)
{
    public async Task<IReadOnlyList<UserResponse>> ListAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var result = await userRepository.ListAsync(companyId, cancellationToken);
        return result.Select(UserResponse.From).ToArray();
    }

    public async Task<UserResponse?> UpdateAsync(User actor, Guid id, UpdateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await userRepository.GetCompanyUserAsync(actor.CompanyId, id, cancellationToken);
        if (user is null) return null;

        ArgumentNullException.ThrowIfNull(request);
        var before = UserResponse.From(user);
        user.UpdateProfile(request.Name, request.Email, request.Permissions, DateTime.UtcNow);
        var other = await userRepository.GetByEmailAsync(user.Email, cancellationToken);
        if (other is not null && other.Id != id)
            throw new ArgumentException("Este e-mail já está cadastrado.", nameof(request));

        FieldChange[] fields =
        [
            new("Nome", before.Name, user.Name),
            new("E-mail", before.Email, user.Email),
            new("Permissões", string.Join(", ", before.Permissions), string.Join(", ", user.Permissions))
        ];
        var changes = fields.Where(field => field.Before != field.After).ToArray();
        if (changes.Length > 0)
            await userRepository.UpdateProfileAsync(user, actor, changes, cancellationToken);
        return UserResponse.From(user);
    }
}
