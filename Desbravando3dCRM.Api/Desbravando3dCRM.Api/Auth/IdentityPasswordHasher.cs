using Desbravando3dCRM.Domain.Entities;
using Desbravando3dCRM.Domain.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace Desbravando3dCRM.Api.Auth;

public sealed class IdentityPasswordHasher : IPasswordHasher
{
    private readonly PasswordHasher<User> _hasher = new();

    public string Hash(User user, string password) => _hasher.HashPassword(user, password);

    public bool Verify(User user, string password) =>
        user.PasswordHash is not null &&
        _hasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;
}
