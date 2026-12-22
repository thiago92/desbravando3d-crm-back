using Desbravando3dCRM.Domain.Entities;
using Desbravando3dCRM.Domain.History;

namespace Desbravando3dCRM.Domain.Interfaces;

public interface IUserRepository
{
    Task<bool> AnyAsync(CancellationToken cancellationToken = default);
    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<User?> GetCompanyUserAsync(Guid companyId, Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<User>> ListAsync(Guid companyId, CancellationToken cancellationToken = default);
    Task AddAsync(User user, User actor, CancellationToken cancellationToken = default);
    Task InvalidateSessionsAsync(User user, CancellationToken cancellationToken = default);
    Task UpdateProfileAsync(User user, User actor, IReadOnlyList<FieldChange> changes,
        CancellationToken cancellationToken = default);
}
