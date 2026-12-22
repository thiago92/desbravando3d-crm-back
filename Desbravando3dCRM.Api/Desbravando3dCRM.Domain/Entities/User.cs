using Desbravando3dCRM.Domain.Authorization;

namespace Desbravando3dCRM.Domain.Entities;

public sealed class User : Entity<Guid>
{
    private User() { }

    public Guid CompanyId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string? PasswordHash { get; private set; }
    public bool IsAdmin { get; private set; }
    public bool IsActive { get; private set; }
    public int SessionVersion { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public IReadOnlyList<string> Permissions { get; private set; } = [];

    public IReadOnlyList<string> EffectivePermissions =>
        IsAdmin ? PermissionCatalog.All.Order(StringComparer.Ordinal).ToArray() : Permissions;

    public static User CreateAdmin(string name, string email, DateTime nowUtc)
        => Create(Guid.NewGuid(), name, email, [], true, nowUtc);

    public static User Invite(Guid companyId, string name, string email, IEnumerable<string> permissions, DateTime nowUtc)
        => Create(companyId, name, email, permissions, false, nowUtc);

    public static User InviteAdmin(Guid companyId, string name, string email, DateTime nowUtc)
        => Create(companyId, name, email, [], true, nowUtc);

    public static User Restore(Guid id, Guid companyId, string name, string email, string? passwordHash,
        bool isAdmin, bool isActive, int sessionVersion, DateTime createdAtUtc,
        DateTime updatedAtUtc, IEnumerable<string> permissions)
        => new()
        {
            Id = id,
            CompanyId = companyId,
            Name = name,
            Email = email,
            PasswordHash = passwordHash,
            IsAdmin = isAdmin,
            IsActive = isActive,
            SessionVersion = sessionVersion,
            CreatedAtUtc = createdAtUtc,
            UpdatedAtUtc = updatedAtUtc,
            Permissions = isAdmin ? [] : NormalizeStaffPermissions(permissions)
        };

    public void UpdateProfile(string name, string email, IEnumerable<string> permissions, DateTime nowUtc)
    {
        if (IsAdmin)
            throw new InvalidOperationException("O administrador inicial não é editado como funcionário.");

        Name = ValidateName(name);
        Email = NormalizeEmail(email);
        Permissions = NormalizeStaffPermissions(permissions);
        SessionVersion++;
        UpdatedAtUtc = nowUtc;
    }

    public void SetPasswordHash(string passwordHash, DateTime nowUtc)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException("Hash de senha obrigatório.", nameof(passwordHash));

        PasswordHash = passwordHash;
        SessionVersion++;
        UpdatedAtUtc = nowUtc;
    }

    public void InvalidateSessions(DateTime nowUtc)
    {
        SessionVersion++;
        UpdatedAtUtc = nowUtc;
    }

    private static User Create(Guid companyId, string name, string email, IEnumerable<string> permissions,
        bool isAdmin, DateTime nowUtc) => new()
    {
        Id = Guid.NewGuid(),
        CompanyId = companyId != Guid.Empty ? companyId : throw new ArgumentException("Empresa obrigatória."),
        Name = ValidateName(name),
        Email = NormalizeEmail(email),
        IsAdmin = isAdmin,
        IsActive = true,
        SessionVersion = 1,
        CreatedAtUtc = nowUtc,
        UpdatedAtUtc = nowUtc,
        Permissions = isAdmin ? [] : NormalizeStaffPermissions(permissions)
    };

    private static IReadOnlyList<string> NormalizeStaffPermissions(IEnumerable<string> permissions)
    {
        var normalized = PermissionCatalog.Normalize(permissions);
        if (normalized.Contains("users:manage"))
            throw new ArgumentException("Gestão de usuários é reservada ao administrador.", nameof(permissions));

        return normalized;
    }

    private static string ValidateName(string name)
    {
        var value = name?.Trim() ?? string.Empty;
        return value.Length is > 0 and <= 120
            ? value
            : throw new ArgumentException("Nome deve ter de 1 a 120 caracteres.", nameof(name));
    }

    private static string NormalizeEmail(string email)
    {
        var value = email?.Trim().ToLowerInvariant() ?? string.Empty;
        var at = value.IndexOf('@');
        if (value.Length is < 3 or > 254 ||
            value.Contains(' ') || at <= 0 || at == value.Length - 1 ||
            !value[(at + 1)..].Contains('.'))
            throw new ArgumentException("E-mail inválido.", nameof(email));

        return value;
    }
}
