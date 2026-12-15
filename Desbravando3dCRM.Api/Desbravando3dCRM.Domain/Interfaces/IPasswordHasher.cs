using Desbravando3dCRM.Domain.Entities;

namespace Desbravando3dCRM.Domain.Interfaces;

public interface IPasswordHasher
{
    string Hash(User user, string password);
    bool Verify(User user, string password);
}
