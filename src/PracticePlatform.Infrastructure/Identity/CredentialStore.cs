using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PracticePlatform.Domain.Common;
using PracticePlatform.Domain.Identity;
using PracticePlatform.Infrastructure.Persistence;

namespace PracticePlatform.Infrastructure.Identity;

/// <summary>
/// ASP.NET Core Identity store backed by <see cref="PlatformDbContext"/>
/// (DD-001 decision #4). One generic implementation serves tenant users and
/// platform operators through <see cref="ICredentialAccount"/>. Because every
/// write goes through the platform DbContext, identity changes are audited,
/// tenant-guarded and hash-chained like all other data — and user lookups run
/// under the ambient tenant filter, which makes Identity's duplicate-username
/// check per-tenant automatically.
///
/// UserName maps to Email: accounts sign in with their email address.
/// </summary>
internal sealed class CredentialStore<TAccount>(PlatformDbContext db) :
    IUserStore<TAccount>,
    IUserPasswordStore<TAccount>,
    IUserLockoutStore<TAccount>,
    IUserSecurityStampStore<TAccount>
    where TAccount : Entity, ICredentialAccount
{
    public void Dispose()
    {
        // The DbContext is owned by the DI scope, not the store.
    }

    public Task<string> GetUserIdAsync(TAccount user, CancellationToken cancellationToken)
        => Task.FromResult(user.Id.ToString());

    public Task<string?> GetUserNameAsync(TAccount user, CancellationToken cancellationToken)
        => Task.FromResult<string?>(user.Email);

    public Task SetUserNameAsync(TAccount user, string? userName, CancellationToken cancellationToken)
    {
        user.Email = userName ?? throw new ArgumentNullException(nameof(userName));
        return Task.CompletedTask;
    }

    public Task<string?> GetNormalizedUserNameAsync(TAccount user, CancellationToken cancellationToken)
        => Task.FromResult<string?>(user.NormalizedEmail);

    public Task SetNormalizedUserNameAsync(TAccount user, string? normalizedName, CancellationToken cancellationToken)
    {
        user.NormalizedEmail = normalizedName ?? string.Empty;
        return Task.CompletedTask;
    }

    public async Task<IdentityResult> CreateAsync(TAccount user, CancellationToken cancellationToken)
    {
        db.Set<TAccount>().Add(user);
        await db.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success;
    }

    public async Task<IdentityResult> UpdateAsync(TAccount user, CancellationToken cancellationToken)
    {
        await db.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success;
    }

    public async Task<IdentityResult> DeleteAsync(TAccount user, CancellationToken cancellationToken)
    {
        db.Set<TAccount>().Remove(user);
        await db.SaveChangesAsync(cancellationToken);
        return IdentityResult.Success;
    }

    public async Task<TAccount?> FindByIdAsync(string userId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(userId, out var id))
        {
            return null;
        }

        return await db.Set<TAccount>().FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
    }

    public Task<TAccount?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken)
        => db.Set<TAccount>().FirstOrDefaultAsync(a => a.NormalizedEmail == normalizedUserName, cancellationToken);

    public Task SetPasswordHashAsync(TAccount user, string? passwordHash, CancellationToken cancellationToken)
    {
        user.PasswordHash = passwordHash;
        return Task.CompletedTask;
    }

    public Task<string?> GetPasswordHashAsync(TAccount user, CancellationToken cancellationToken)
        => Task.FromResult(user.PasswordHash);

    public Task<bool> HasPasswordAsync(TAccount user, CancellationToken cancellationToken)
        => Task.FromResult(user.PasswordHash is not null);

    public Task<DateTimeOffset?> GetLockoutEndDateAsync(TAccount user, CancellationToken cancellationToken)
        => Task.FromResult<DateTimeOffset?>(user.LockoutEndUtc is { } end
            ? new DateTimeOffset(DateTime.SpecifyKind(end, DateTimeKind.Utc))
            : null);

    public Task SetLockoutEndDateAsync(TAccount user, DateTimeOffset? lockoutEnd, CancellationToken cancellationToken)
    {
        user.LockoutEndUtc = lockoutEnd?.UtcDateTime;
        return Task.CompletedTask;
    }

    public Task<int> IncrementAccessFailedCountAsync(TAccount user, CancellationToken cancellationToken)
    {
        user.FailedLoginAttempts++;
        return Task.FromResult(user.FailedLoginAttempts);
    }

    public Task ResetAccessFailedCountAsync(TAccount user, CancellationToken cancellationToken)
    {
        user.FailedLoginAttempts = 0;
        return Task.CompletedTask;
    }

    public Task<int> GetAccessFailedCountAsync(TAccount user, CancellationToken cancellationToken)
        => Task.FromResult(user.FailedLoginAttempts);

    public Task<bool> GetLockoutEnabledAsync(TAccount user, CancellationToken cancellationToken)
        => Task.FromResult(true);

    public Task SetLockoutEnabledAsync(TAccount user, bool enabled, CancellationToken cancellationToken)
        => Task.CompletedTask;

    public Task SetSecurityStampAsync(TAccount user, string stamp, CancellationToken cancellationToken)
    {
        user.SecurityStamp = stamp;
        return Task.CompletedTask;
    }

    public Task<string?> GetSecurityStampAsync(TAccount user, CancellationToken cancellationToken)
        => Task.FromResult<string?>(user.SecurityStamp);
}
