using Microsoft.EntityFrameworkCore;
using PracticePlatform.Application.Tenancy;
using PracticePlatform.Domain.Tenancy;
using PracticePlatform.Infrastructure.Persistence;

namespace PracticePlatform.Infrastructure.Repositories;

internal sealed class TenantRepository(PlatformDbContext db) : ITenantRepository
{
    public void Add(Tenant tenant) => db.Tenants.Add(tenant);

    public Task<Tenant?> GetAsync(Guid id, CancellationToken cancellationToken = default)
        => db.Tenants.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken = default)
        => db.Tenants.AnyAsync(t => t.Code == code, cancellationToken);

    public async Task<IReadOnlyList<Tenant>> ListAsync(CancellationToken cancellationToken = default)
        => await db.Tenants.OrderBy(t => t.Code).ToListAsync(cancellationToken);
}
