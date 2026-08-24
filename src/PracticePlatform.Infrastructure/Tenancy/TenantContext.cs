using PracticePlatform.Application.Abstractions;

namespace PracticePlatform.Infrastructure.Tenancy;

/// <summary>
/// Scoped per request. Set exactly once — by the tenant-resolution middleware
/// (authenticated claim) or the login flow (resolved tenant code) — and
/// immutable afterwards so nothing downstream can widen the tenant boundary.
/// </summary>
public sealed class TenantContext : ITenantContext, ITenantContextSetter
{
    public Guid? TenantId { get; private set; }

    public void SetTenant(Guid tenantId)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("Tenant id cannot be empty.", nameof(tenantId));
        }

        if (TenantId is { } existing && existing != tenantId)
        {
            throw new InvalidOperationException("The tenant context is already set for this request.");
        }

        TenantId = tenantId;
    }
}
