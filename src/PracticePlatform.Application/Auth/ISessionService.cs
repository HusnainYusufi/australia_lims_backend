using PracticePlatform.Domain.Identity;

namespace PracticePlatform.Application.Auth;

public sealed record SessionSubject(SessionSubjectType Type, Guid Id, Guid? TenantId);

/// <summary>Returned once at login/refresh; the refresh token plaintext is never stored or logged.</summary>
public sealed record SessionTicket(Guid SessionId, string RefreshToken, DateTime AbsoluteExpiryUtc);

public enum SessionCheckStatus
{
    Valid,
    NotFound,
    Revoked,
    IdleExpired,
    AbsoluteExpired,
}

public enum RefreshStatus
{
    Rotated,

    /// <summary>Unknown, revoked, expired, or replayed token. Callers respond uniformly (anti-enumeration).</summary>
    Rejected,
}

public sealed record RefreshResult(RefreshStatus Status, SessionSubject? Subject, SessionTicket? Ticket);

/// <summary>
/// Server-side session lifecycle (FR-IAM-07, DD-001 decisions #5/#6). The
/// implementation owns refresh-token hashing, rotation, reuse detection, and
/// writes SessionExpired / SecurityAlert audit events at the transitions it
/// detects.
/// </summary>
public interface ISessionService
{
    Task<SessionTicket> CreateAsync(SessionSubject subject, CancellationToken cancellationToken = default);

    /// <summary>Per-request check; touches last-activity (write-throttled) when valid.</summary>
    Task<SessionCheckStatus> ValidateAndTouchAsync(Guid sessionId, CancellationToken cancellationToken = default);

    Task<RefreshResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);

    Task RevokeAsync(Guid sessionId, SessionRevocationReason reason, CancellationToken cancellationToken = default);

    Task RevokeAllForSubjectAsync(SessionSubjectType subjectType, Guid subjectId, SessionRevocationReason reason, CancellationToken cancellationToken = default);
}
