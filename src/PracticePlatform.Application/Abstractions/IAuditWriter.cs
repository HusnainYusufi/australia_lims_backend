namespace PracticePlatform.Application.Abstractions;

/// <summary>
/// Writes explicit (non-entity-change) audit events — logins, logouts,
/// security alerts, record views — into the same hash-chained store as the
/// automatic entity audit (FR-IAM-11).
/// </summary>
public interface IAuditWriter
{
    /// <param name="tenantBucket">The tenant chain the event belongs to; <see cref="Guid.Empty"/> for platform-level events.</param>
    /// <param name="actorId">The acting principal, when known — during login the request has no authenticated user yet.</param>
    Task WriteAsync(
        string action,
        string entityType,
        string? entityId,
        object? payload,
        Guid tenantBucket,
        Guid? actorId,
        CancellationToken cancellationToken = default);
}
