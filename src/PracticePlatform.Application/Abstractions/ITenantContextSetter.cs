namespace PracticePlatform.Application.Abstractions;

/// <summary>
/// Write-side of the tenant context. Used in exactly two places: the tenant
/// resolution middleware (from the authenticated claim) and the login flow
/// (after resolving the tenant code, before any user query). Nothing else may
/// set the tenant.
/// </summary>
public interface ITenantContextSetter
{
    void SetTenant(Guid tenantId);
}
