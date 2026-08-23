using PracticePlatform.Domain.Tenancy;

namespace PracticePlatform.Application.Tenancy;

public sealed record TenantDto(Guid Id, string Code, string Name, string Status, DateTime CreatedAtUtc)
{
    public static TenantDto From(Tenant tenant)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        return new TenantDto(tenant.Id, tenant.Code, tenant.Name, tenant.Status.ToString(), tenant.CreatedAtUtc);
    }
}
