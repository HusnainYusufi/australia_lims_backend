using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace PracticePlatform.Domain.Auditing;

/// <summary>
/// Computes the tamper-evidence hash for an audit event (NFR-AUD-03).
/// The canonical string covers every attested field plus the previous row's
/// hash, so the chain breaks if any historical row is altered or removed.
/// </summary>
public static class AuditHasher
{
    public static string ComputeHash(AuditEvent auditEvent)
    {
        ArgumentNullException.ThrowIfNull(auditEvent);

        var canonical = string.Join('|',
            auditEvent.TenantId.ToString("N"),
            auditEvent.UserId?.ToString("N") ?? string.Empty,
            auditEvent.Action,
            auditEvent.EntityType,
            auditEvent.EntityId ?? string.Empty,
            auditEvent.OccurredAtUtc.ToString("O", CultureInfo.InvariantCulture),
            auditEvent.PayloadJson ?? string.Empty,
            auditEvent.SourceIp ?? string.Empty,
            auditEvent.CorrelationId ?? string.Empty,
            auditEvent.PreviousHash ?? string.Empty);

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }
}
