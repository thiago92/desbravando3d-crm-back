namespace Desbravando3dCRM.Domain.History;

public static class HistoryCatalog
{
    private static readonly Dictionary<string, string> Areas = new(StringComparer.Ordinal)
    {
        ["order"] = "orders",
        ["consignment"] = "consignments",
        ["contact"] = "contacts",
        ["product"] = "products",
        ["filament"] = "supplies",
        ["unit-supply"] = "supplies",
        ["pricing-margin"] = "pricing",
        ["energy-printer"] = "pricing",
        ["finance"] = "finance",
        ["user"] = "users"
    };

    public static string AreaFor(string type) => Areas.TryGetValue(type, out var area)
        ? area : throw new ArgumentException("Tipo de referência inválido.");

    public static string ReadPermission(string area) => Areas.ContainsValue(area)
        ? area == "users" ? "users:manage" : $"{area}:view"
        : throw new ArgumentException("Área inválida.");
}

public sealed record HistoryReference(string Type, string Id);
public sealed record FieldChange(string Field, string? Before, string? After);
public sealed record HistoryEvent(string Id, HistoryReference Reference, DateTime OccurredAt,
    string Actor, string Summary, IReadOnlyList<FieldChange> Changes);
public sealed record HistoryPage(IReadOnlyList<HistoryEvent> Events, long Total);

public interface IHistoryRepository
{
    Task<HistoryPage> ListAsync(Guid companyId, string area, HistoryReference? reference,
        long offset, int pageSize, CancellationToken cancellationToken);
}
