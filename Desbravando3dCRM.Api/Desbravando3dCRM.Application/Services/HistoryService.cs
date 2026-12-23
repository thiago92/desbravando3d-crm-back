using Desbravando3dCRM.Domain.Entities;
using Desbravando3dCRM.Domain.History;

namespace Desbravando3dCRM.Application.Services;

public sealed class HistoryService(IHistoryRepository historyRepository)
{
    public Task<HistoryPage> ListAsync(User viewer, string area, string? type, string? id,
        int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var permission = HistoryCatalog.ReadPermission(area);
        if (!viewer.IsActive || viewer.CompanyId == Guid.Empty || !viewer.EffectivePermissions.Contains(permission))
            throw new UnauthorizedAccessException();

        if (page < 1 || pageSize is not (10 or 20 or 30))
            throw new ArgumentException("Informe página positiva e tamanho 10, 20 ou 30.");

        HistoryReference? reference = null;
        if (type is not null || id is not null)
        {
            if (type is null || HistoryCatalog.AreaFor(type) != area ||
                string.IsNullOrWhiteSpace(id) || id.Length > 128 || id.Trim() != id)
                throw new ArgumentException("Informe tipo e ID válidos para a área.");

            reference = new(type, id);
        }

        return historyRepository.ListAsync(viewer.CompanyId, area, reference, (long)(page - 1) * pageSize,
            pageSize, cancellationToken);
    }
}
