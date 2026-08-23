namespace PracticePlatform.Domain.Auditing;

/// <summary>
/// One row in the append-only audit store (FR-IAM-11, NFR-AUD-01..06).
/// Rows are hash-chained per tenant: <see cref="Hash"/> covers the row content
/// plus <see cref="PreviousHash"/>, so removing or altering any historical row
/// breaks the chain and is detectable. A database trigger additionally rejects
/// UPDATE/DELETE so the store is immutable to every application user.
/// </summary>
public sealed class AuditEvent
{
    /// <summary>Database-assigned, monotonically increasing within the store.</summary>
    public long Id { get; init; }

    /// <summary><see cref="Guid.Empty"/> for platform-level actions (e.g. tenant provisioning).</summary>
    public Guid TenantId { get; init; }

    public Guid? UserId { get; init; }

    /// <summary>One of <see cref="AuditActions"/>.</summary>
    public required string Action { get; init; }

    public required string EntityType { get; init; }

    public string? EntityId { get; init; }

    /// <summary>JSON snapshot of the change (new values on create; old/new pairs on amend). Sensitive fields are redacted.</summary>
    public string? PayloadJson { get; init; }

    public DateTime OccurredAtUtc { get; init; }

    public string? SourceIp { get; init; }

    public string? CorrelationId { get; init; }

    public string? PreviousHash { get; set; }

    public string Hash { get; set; } = string.Empty;
}
