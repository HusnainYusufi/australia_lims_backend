using System.Text.RegularExpressions;
using PracticePlatform.Domain.Common;

namespace PracticePlatform.Domain.Tenancy;

/// <summary>
/// The tenancy root (FR-PLAT-01). Every other record in the platform hangs off
/// exactly one tenant. Tenants themselves are platform-level records and are
/// not tenant-scoped.
/// </summary>
public sealed partial class Tenant : AuditableEntity
{
    private Tenant(string code, string name)
    {
        Code = code;
        Name = name;
        Status = TenantStatus.Active;
    }

    /// <summary>Stable, URL-safe identifier used in configuration and support tooling.</summary>
    public string Code { get; private set; }

    public string Name { get; private set; }

    public TenantStatus Status { get; private set; }

    public static Tenant Create(string code, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        code = code.Trim().ToLowerInvariant();
        name = name.Trim();

        if (!CodePattern().IsMatch(code))
        {
            throw new DomainException("Tenant code must be 3-32 characters using only a-z, 0-9 or hyphen.");
        }

        return new Tenant(code, name);
    }

    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
    }

    public void Suspend() => Status = TenantStatus.Suspended;

    public void Reactivate() => Status = TenantStatus.Active;

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{1,30}[a-z0-9]$")]
    private static partial Regex CodePattern();
}
