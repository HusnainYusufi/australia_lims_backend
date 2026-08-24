using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PracticePlatform.Application.Abstractions;
using PracticePlatform.Domain.Auditing;
using PracticePlatform.Domain.Common;
using PracticePlatform.Domain.Identity;
using PracticePlatform.Domain.Organisations;
using PracticePlatform.Domain.Providers;
using PracticePlatform.Domain.Tenancy;

namespace PracticePlatform.Infrastructure.Persistence;

/// <summary>
/// The single data-access chokepoint for the platform. Three guarantees are
/// enforced HERE, not in application code, so no module can opt out:
///
/// 1. Tenant isolation (FR-PLAT-01, NFR-ARC-07): tenant-scoped entities are
///    query-filtered to the current tenant (no tenant context ⇒ no rows), and
///    cross-tenant writes throw.
/// 2. Soft delete (FR-PLAT-10): deletes of <see cref="ISoftDeletable"/>
///    entities become updates that stamp the deletion.
/// 3. Audit (FR-IAM-11, NFR-AUD-01..03): every create/amend/delete emits a
///    hash-chained <see cref="AuditEvent"/> in the same transaction as the
///    change it records.
/// </summary>
public sealed class PlatformDbContext(
    DbContextOptions<PlatformDbContext> options,
    ITenantContext tenantContext,
    IRequestContext requestContext,
    IClock clock) : DbContext(options), IUnitOfWork
{
    /// <summary>Credential/secret properties that must never appear in audit payloads (NFR-SEC-02).</summary>
    private static readonly HashSet<string> RedactedProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        nameof(User.PasswordHash),
        nameof(User.MfaSecret),
        nameof(User.SecurityStamp),
        nameof(Session.RefreshTokenHash),
        nameof(Session.PriorRefreshTokenHash),
    };

    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<Organisation> Organisations => Set<Organisation>();

    public DbSet<PracticeGroup> PracticeGroups => Set<PracticeGroup>();

    public DbSet<PracticeLocation> PracticeLocations => Set<PracticeLocation>();

    public DbSet<Room> Rooms => Set<Room>();

    public DbSet<Provider> Providers => Set<Provider>();

    public DbSet<ProviderLocation> ProviderLocations => Set<ProviderLocation>();

    public DbSet<User> Users => Set<User>();

    public DbSet<UserLocationRole> UserLocationRoles => Set<UserLocationRole>();

    public DbSet<PlatformOperator> PlatformOperators => Set<PlatformOperator>();

    public DbSet<Session> Sessions => Set<Session>();

    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    internal Guid? CurrentTenantId => tenantContext.TenantId;

    public override int SaveChanges()
        => throw new NotSupportedException("Use SaveChangesAsync — synchronous saves bypass the audit pipeline.");

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
        => throw new NotSupportedException("Use SaveChangesAsync — synchronous saves bypass the audit pipeline.");

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        => SaveChangesAsync(acceptAllChangesOnSuccess: true, cancellationToken);

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var nowUtc = clock.UtcNow;

        EnforceTenantBoundary();
        ConvertDeletesToSoftDeletes(nowUtc);
        ApplyAuditStamps(nowUtc);

        // Explicit events added through IAuditWriter arrive un-hashed and must
        // join the same per-tenant chain as the generated entity audit.
        var manualAuditEvents = ChangeTracker.Entries<AuditEvent>()
            .Where(e => e.State == EntityState.Added && string.IsNullOrEmpty(e.Entity.Hash))
            .Select(e => e.Entity)
            .ToList();
        var generatedAuditEvents = BuildAuditEvents(nowUtc);
        var auditEvents = generatedAuditEvents.Concat(manualAuditEvents).ToList();

        if (auditEvents.Count == 0)
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        // The audit rows must commit atomically with the changes they record,
        // and hash-chaining needs a stable "last hash" per tenant, so the whole
        // save runs inside one transaction holding a per-tenant advisory lock.
        var ownsTransaction = Database.CurrentTransaction is null;
        var transaction = ownsTransaction ? await Database.BeginTransactionAsync(cancellationToken) : null;
        await using (transaction)
        {
            foreach (var tenantGroup in auditEvents.GroupBy(e => e.TenantId))
            {
                await ChainAuditEventsAsync(tenantGroup.Key, tenantGroup, cancellationToken);
            }

            AuditEvents.AddRange(generatedAuditEvents);
            var result = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return result;
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PlatformDbContext).Assembly);
        ApplyGlobalFilters(modelBuilder);
    }

    private void EnforceTenantBoundary()
    {
        foreach (var entry in ChangeTracker.Entries<ITenantScoped>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    if (entry.Entity.TenantId == Guid.Empty)
                    {
                        entry.Entity.TenantId = CurrentTenantId
                            ?? throw new InvalidOperationException(
                                $"Cannot create '{entry.Metadata.DisplayName()}' without a tenant context.");
                    }
                    else if (CurrentTenantId is { } addTenant && entry.Entity.TenantId != addTenant)
                    {
                        throw new InvalidOperationException("Cross-tenant write rejected.");
                    }

                    break;

                case EntityState.Modified:
                case EntityState.Deleted:
                    if (entry.Property(e => e.TenantId).IsModified)
                    {
                        throw new InvalidOperationException("The tenant of a record cannot be changed.");
                    }

                    if (CurrentTenantId is { } tenant && entry.Entity.TenantId != tenant)
                    {
                        throw new InvalidOperationException("Cross-tenant write rejected.");
                    }

                    break;

                default:
                    break;
            }
        }
    }

    private void ConvertDeletesToSoftDeletes(DateTime nowUtc)
    {
        foreach (var entry in ChangeTracker.Entries<ISoftDeletable>())
        {
            if (entry.State != EntityState.Deleted)
            {
                continue;
            }

            entry.State = EntityState.Modified;
            entry.Entity.DeletedAtUtc = nowUtc;
            entry.Entity.DeletedByUserId = requestContext.UserId;
        }
    }

    private void ApplyAuditStamps(DateTime nowUtc)
    {
        foreach (var entry in ChangeTracker.Entries<IAuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAtUtc = nowUtc;
                entry.Entity.CreatedByUserId = requestContext.UserId;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.ModifiedAtUtc = nowUtc;
                entry.Entity.ModifiedByUserId = requestContext.UserId;
            }
        }
    }

    private List<AuditEvent> BuildAuditEvents(DateTime nowUtc)
    {
        var events = new List<AuditEvent>();

        foreach (var entry in ChangeTracker.Entries())
        {
            // Sessions are excluded from automatic entity audit: the security
            // trail is the explicit Login/Logout/SessionExpired/SecurityAlert
            // events, without per-minute activity-touch noise (DD-001).
            if (entry.Entity is AuditEvent or Session)
            {
                continue;
            }

            string action;
            Dictionary<string, object?>? payload;
            switch (entry.State)
            {
                case EntityState.Added:
                    action = AuditActions.Create;
                    payload = SnapshotCurrentValues(entry);
                    break;

                case EntityState.Modified:
                    var deletedProperty = entry.Entity is ISoftDeletable
                        ? entry.Property(nameof(ISoftDeletable.DeletedAtUtc))
                        : null;
                    var isSoftDelete = deletedProperty is { IsModified: true, CurrentValue: not null };
                    action = isSoftDelete ? AuditActions.Delete : AuditActions.Amend;
                    payload = SnapshotModifiedValues(entry);
                    break;

                case EntityState.Deleted:
                    action = AuditActions.HardDelete;
                    payload = SnapshotOriginalValues(entry);
                    break;

                default:
                    continue;
            }

            events.Add(new AuditEvent
            {
                TenantId = entry.Entity is ITenantScoped scoped ? scoped.TenantId : Guid.Empty,
                UserId = requestContext.UserId,
                Action = action,
                EntityType = entry.Metadata.ClrType.Name,
                EntityId = GetPrimaryKeyValue(entry),
                PayloadJson = payload is null ? null : JsonSerializer.Serialize(payload),
                OccurredAtUtc = nowUtc,
                SourceIp = requestContext.IpAddress,
                CorrelationId = requestContext.CorrelationId,
            });
        }

        return events;
    }

    private async Task ChainAuditEventsAsync(Guid tenantKey, IEnumerable<AuditEvent> events, CancellationToken cancellationToken)
    {
        // Serialise chain writers per tenant for the duration of the transaction;
        // hashtextextended gives a stable 64-bit advisory-lock key.
        var lockKey = $"audit-chain:{tenantKey:N}";
        await Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))", cancellationToken);

        var previousHash = await Database
            .SqlQuery<string?>($"""SELECT hash AS "Value" FROM audit.audit_events WHERE tenant_id = {tenantKey} ORDER BY id DESC LIMIT 1""")
            .FirstOrDefaultAsync(cancellationToken);

        foreach (var auditEvent in events)
        {
            auditEvent.PreviousHash = previousHash;
            auditEvent.Hash = AuditHasher.ComputeHash(auditEvent);
            previousHash = auditEvent.Hash;
        }
    }

    private static Dictionary<string, object?> SnapshotCurrentValues(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry)
    {
        var values = new Dictionary<string, object?>();
        foreach (var property in entry.Properties)
        {
            values[property.Metadata.Name] = RedactedProperties.Contains(property.Metadata.Name)
                ? "[REDACTED]"
                : property.CurrentValue;
        }

        return values;
    }

    private static Dictionary<string, object?> SnapshotModifiedValues(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry)
    {
        var values = new Dictionary<string, object?>();
        foreach (var property in entry.Properties)
        {
            if (!property.IsModified)
            {
                continue;
            }

            if (RedactedProperties.Contains(property.Metadata.Name))
            {
                values[property.Metadata.Name] = "[REDACTED]";
                continue;
            }

            values[property.Metadata.Name] = new Dictionary<string, object?>
            {
                ["old"] = property.OriginalValue,
                ["new"] = property.CurrentValue,
            };
        }

        return values;
    }

    private static Dictionary<string, object?> SnapshotOriginalValues(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry)
    {
        var values = new Dictionary<string, object?>();
        foreach (var property in entry.Properties)
        {
            values[property.Metadata.Name] = RedactedProperties.Contains(property.Metadata.Name)
                ? "[REDACTED]"
                : property.OriginalValue;
        }

        return values;
    }

    private static string? GetPrimaryKeyValue(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry)
    {
        var key = entry.Metadata.FindPrimaryKey();
        if (key is null)
        {
            return null;
        }

        var parts = key.Properties
            .Select(p => entry.Property(p.Name).CurrentValue?.ToString())
            .Where(v => v is not null);
        return string.Join('|', parts);
    }

    private void ApplyGlobalFilters(ModelBuilder modelBuilder)
    {
        var currentTenantProperty = typeof(PlatformDbContext)
            .GetProperty(nameof(CurrentTenantId), BindingFlags.Instance | BindingFlags.NonPublic)!;

        foreach (var entityType in modelBuilder.Model.GetEntityTypes().ToList())
        {
            if (entityType.IsOwned())
            {
                continue;
            }

            var clrType = entityType.ClrType;
            var parameter = Expression.Parameter(clrType, "e");
            Expression? filter = null;

            if (typeof(ITenantScoped).IsAssignableFrom(clrType))
            {
                // e => CurrentTenantId != null && (Guid?)e.TenantId == CurrentTenantId
                // Deny by default: with no tenant context, tenant-scoped queries return nothing.
                var currentTenant = Expression.Property(Expression.Constant(this), currentTenantProperty);
                var entityTenant = Expression.Convert(
                    Expression.Property(parameter, nameof(ITenantScoped.TenantId)),
                    typeof(Guid?));
                filter = Expression.AndAlso(
                    Expression.NotEqual(currentTenant, Expression.Constant(null, typeof(Guid?))),
                    Expression.Equal(entityTenant, currentTenant));
            }

            if (typeof(ISoftDeletable).IsAssignableFrom(clrType))
            {
                var notDeleted = Expression.Equal(
                    Expression.Property(parameter, nameof(ISoftDeletable.DeletedAtUtc)),
                    Expression.Constant(null, typeof(DateTime?)));
                filter = filter is null ? notDeleted : Expression.AndAlso(filter, notDeleted);
            }

            if (filter is not null)
            {
                modelBuilder.Entity(clrType).HasQueryFilter(Expression.Lambda(filter, parameter));
            }
        }
    }
}
