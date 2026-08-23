using PracticePlatform.Domain.Tenancy;

namespace PracticePlatform.Application.Tenancy;

public interface ITenantRepository
{
    void Add(Tenant tenant);

    Task<Tenant?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Tenant>> ListAsync(CancellationToken cancellationToken = default);
}
