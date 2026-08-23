namespace PracticePlatform.Domain.Common;

/// <summary>
/// Marks an entity as belonging to exactly one tenant (FR-PLAT-01).
/// The data-access layer enforces the boundary: reads are filtered to the
/// current tenant and cross-tenant writes are rejected. Application code
/// never widens this scope.
/// </summary>
public interface ITenantScoped
{
    Guid TenantId { get; set; }
}
