using System.Text.Json;
using PracticePlatform.Application.Abstractions;
using PracticePlatform.Domain.Auditing;
using PracticePlatform.Infrastructure.Persistence;

namespace PracticePlatform.Infrastructure.Auditing;

/// <summary>
/// Appends explicit audit events (logins, security alerts, record views) to
/// the store. The events are added with an empty hash and picked up by the
/// DbContext save pipeline, which chains them per tenant exactly like the
/// automatic entity audit — one store, one chain (FR-IAM-11).
/// </summary>
internal sealed class AuditWriter(
    PlatformDbContext db,
    IRequestContext requestContext,
    IClock clock) : IAuditWriter
{
    public async Task WriteAsync(
        string action,
        string entityType,
        string? entityId,
        object? payload,
        Guid tenantBucket,
        Guid? actorId,
        CancellationToken cancellationToken = default)
    {
        db.AuditEvents.Add(new AuditEvent
        {
            TenantId = tenantBucket,
            UserId = actorId ?? requestContext.UserId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            PayloadJson = payload is null ? null : JsonSerializer.Serialize(payload),
            OccurredAtUtc = clock.UtcNow,
            SourceIp = requestContext.IpAddress,
            CorrelationId = requestContext.CorrelationId,
        });

        await db.SaveChangesAsync(cancellationToken);
    }
}
