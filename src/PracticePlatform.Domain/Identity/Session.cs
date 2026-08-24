using PracticePlatform.Domain.Common;

namespace PracticePlatform.Domain.Identity;

/// <summary>
/// A server-side authentication session (FR-IAM-07) — the source of truth for
/// whether a login is still valid. Access JWTs carry this session's id and are
/// checked against it on every request, so forced logout and timeout are
/// immediate rather than "when the token expires".
///
/// Refresh tokens are stored only as SHA-256 hashes and rotate on every use;
/// <see cref="PriorRefreshTokenHash"/> keeps the superseded hash so a replayed
/// (stolen) token is detected and revokes the session (DD-001 decision #6).
///
/// Sessions are excluded from automatic entity auditing — the security trail
/// is the explicit Login / Logout / SessionExpired / SecurityAlert events,
/// without a per-minute activity-touch noise floor.
/// </summary>
public sealed class Session : Entity
{
    public SessionSubjectType SubjectType { get; set; }

    public Guid SubjectId { get; set; }

    /// <summary>Null for platform operators.</summary>
    public Guid? TenantId { get; set; }

    public required string RefreshTokenHash { get; set; }

    public string? PriorRefreshTokenHash { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime LastActivityAtUtc { get; set; }

    public DateTime AbsoluteExpiryUtc { get; set; }

    public DateTime? RevokedAtUtc { get; set; }

    public SessionRevocationReason? RevokedReason { get; set; }

    public string? Ip { get; set; }

    public string? UserAgent { get; set; }

    public bool IsRevoked => RevokedAtUtc is not null;
}
