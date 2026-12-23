using Desbravando3dCRM.Domain.Entities;
using Desbravando3dCRM.Domain.Interfaces;

namespace Desbravando3dCRM.Application.Services;

public sealed class AdminBootstrapService(IUserRepository userRepository, IPasswordHasher passwords)
{
    public async Task<bool> CreateFirstAdminAsync(string name, string email, string password,
        CancellationToken cancellationToken = default)
    {
        if (await userRepository.AnyAsync(cancellationToken))
            return false;

        if (string.IsNullOrWhiteSpace(password) || password.Length < 12)
            throw new ArgumentException("A senha inicial deve ter pelo menos 12 caracteres.", nameof(password));

        var admin = User.CreateAdmin(name, email, DateTime.UtcNow);
        admin.SetPasswordHash(passwords.Hash(admin, password), DateTime.UtcNow);
        await userRepository.AddAsync(admin, admin, cancellationToken);
        return true;
    }
}
