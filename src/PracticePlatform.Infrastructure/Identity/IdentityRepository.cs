using Microsoft.EntityFrameworkCore;
using PracticePlatform.Application.Auth;
using PracticePlatform.Domain.Identity;
using PracticePlatform.Domain.Tenancy;
using PracticePlatform.Infrastructure.Persistence;

namespace PracticePlatform.Infrastructure.Identity;

/// <summary>
/// User lookups run under the ambient tenant filter — callers must have set
/// the tenant context first (the login flow does so after resolving the tenant
/// code). No query here bypasses the tenant boundary.
/// </summary>
internal sealed class IdentityRepository(PlatformDbContext db) : IIdentityRepository
{
    public Task<Tenant?> FindTenantByCodeAsync(string code, CancellationToken cancellationToken = default)
        => db.Tenants.FirstOrDefaultAsync(t => t.Code == code, cancellationToken);

    public Task<User?> FindUserByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default)
        => db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);

    public Task<User?> FindUserByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => db.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public Task<PlatformOperator?> FindOperatorByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default)
        => db.PlatformOperators.FirstOrDefaultAsync(o => o.NormalizedEmail == normalizedEmail, cancellationToken);

    public Task<PlatformOperator?> FindOperatorByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => db.PlatformOperators.FirstOrDefaultAsync(o => o.Id == id, cancellationToken);
}
