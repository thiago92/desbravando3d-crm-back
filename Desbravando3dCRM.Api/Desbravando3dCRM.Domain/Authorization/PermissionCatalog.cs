namespace Desbravando3dCRM.Domain.Authorization;

public static class PermissionCatalog
{
    private static readonly string[] ManageableAreas =
    [
        "products", "supplies", "pricing", "orders", "consignments", "contacts", "finance"
    ];

    private static readonly HashSet<string> Allowed = BuildAllowed();

    public static IReadOnlyCollection<string> All => Allowed;

    public static IReadOnlyList<string> Normalize(IEnumerable<string> codes)
    {
        ArgumentNullException.ThrowIfNull(codes);
        var result = new HashSet<string>(StringComparer.Ordinal);

        foreach (var code in codes)
        {
            if (!Allowed.Contains(code))
                throw new ArgumentException($"Permissão inválida: {code}", nameof(codes));

            result.Add(code);
            if (code != "users:manage" && code.EndsWith(":manage", StringComparison.Ordinal))
                result.Add(code[..^":manage".Length] + ":view");
        }

        if (result.Count == 0)
            throw new ArgumentException("Selecione ao menos uma permissão.", nameof(codes));

        return result.Order(StringComparer.Ordinal).ToArray();
    }

    private static HashSet<string> BuildAllowed()
    {
        var result = new HashSet<string>(StringComparer.Ordinal)
        {
            "dashboard:view", "audit:view", "users:manage"
        };

        foreach (var area in ManageableAreas)
        {
            result.Add($"{area}:view");
            result.Add($"{area}:manage");
        }

        return result;
    }
}
