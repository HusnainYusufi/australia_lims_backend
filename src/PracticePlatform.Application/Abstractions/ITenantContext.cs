namespace PracticePlatform.Application.Abstractions;

/// <summary>
/// The tenant the current request is operating as. Null means no tenant
/// context — tenant-scoped queries then return nothing and tenant-scoped
/// writes are rejected (deny by default, FR-PLAT-01).
/// </summary>
public interface ITenantContext
{
    Guid? TenantId { get; }
}
