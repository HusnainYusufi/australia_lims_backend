using PracticePlatform.Domain.Identity;
using PracticePlatform.Domain.Tenancy;

namespace PracticePlatform.Application.Auth;

/// <summary>
/// Identity lookups for the authentication flows. User lookups run under the
/// ambient tenant filter — the login flow resolves the tenant and sets the
/// tenant context BEFORE querying users, so no query here ever bypasses the
/// tenant boundary (DD-001 §4).
/// </summary>
public interface IIdentityRepository
{
    Task<Tenant?> FindTenantByCodeAsync(string code, CancellationToken cancellationToken = default);

    Task<User?> FindUserByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default);

    Task<User?> FindUserByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PlatformOperator?> FindOperatorByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default);

    Task<PlatformOperator?> FindOperatorByIdAsync(Guid id, CancellationToken cancellationToken = default);
}
