using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PracticePlatform.Application.Abstractions;
using PracticePlatform.Application.Auth;
using PracticePlatform.Domain.Auditing;
using PracticePlatform.Domain.Identity;
using PracticePlatform.Infrastructure.Persistence;

namespace PracticePlatform.Infrastructure.Auth;

/// <summary>
/// Server-side session lifecycle (DD-001 §4). Refresh tokens are 256-bit
/// random values stored only as SHA-256 hashes; rotation keeps the superseded
/// hash so a replayed token is detected as theft and revokes the session.
/// Idle/absolute expiry and reuse alerts are audited here, at the point of
/// detection.
/// </summary>
internal sealed class SessionService(
    PlatformDbContext db,
    IOptions<AuthOptions> authOptions,
    IClock clock,
    IRequestContext requestContext,
    IAuditWriter auditWriter) : ISessionService
{
    private const string SessionEntityType = "Session";

    /// <summary>Last-activity writes are throttled to once per this window to avoid write amplification.</summary>
    private static readonly TimeSpan TouchInterval = TimeSpan.FromSeconds(60);

    public async Task<SessionTicket> CreateAsync(SessionSubject subject, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(subject);

        var refreshToken = GenerateRefreshToken();
        var now = clock.UtcNow;
        var session = new Session
        {
            SubjectType = subject.Type,
            SubjectId = subject.Id,
            TenantId = subject.TenantId,
            RefreshTokenHash = Hash(refreshToken),
            CreatedAtUtc = now,
            LastActivityAtUtc = now,
            AbsoluteExpiryUtc = now.AddHours(authOptions.Value.SessionAbsoluteHours),
            Ip = requestContext.IpAddress,
            UserAgent = Truncate(requestContext.UserAgent, 256),
        };

        db.Sessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);

        return new SessionTicket(session.Id, refreshToken, session.AbsoluteExpiryUtc);
    }

    public async Task<SessionCheckStatus> ValidateAndTouchAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        var session = await db.Sessions.FirstOrDefaultAsync(s => s.Id == sessionId, cancellationToken);
        if (session is null)
        {
            return SessionCheckStatus.NotFound;
        }

        if (session.IsRevoked)
        {
            return SessionCheckStatus.Revoked;
        }

        var now = clock.UtcNow;
        if (now >= session.AbsoluteExpiryUtc)
        {
            await ExpireAsync(session, SessionRevocationReason.AbsoluteExpired, now, cancellationToken);
            return SessionCheckStatus.AbsoluteExpired;
        }

        if (now >= session.LastActivityAtUtc.AddMinutes(authOptions.Value.SessionIdleTimeoutMinutes))
        {
            await ExpireAsync(session, SessionRevocationReason.IdleExpired, now, cancellationToken);
            return SessionCheckStatus.IdleExpired;
        }

        if (now - session.LastActivityAtUtc >= TouchInterval)
        {
            session.LastActivityAtUtc = now;
            await db.SaveChangesAsync(cancellationToken);
        }

        return SessionCheckStatus.Valid;
    }

    public async Task<RefreshResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        var hash = Hash(refreshToken);
        var now = clock.UtcNow;

        var session = await db.Sessions.FirstOrDefaultAsync(s => s.RefreshTokenHash == hash, cancellationToken);
        if (session is null)
        {
            // A superseded token being replayed is a theft signal (decision #6):
            // kill the session it belonged to and raise a security alert.
            var reused = await db.Sessions.FirstOrDefaultAsync(s => s.PriorRefreshTokenHash == hash, cancellationToken);
            if (reused is not null)
            {
                if (!reused.IsRevoked)
                {
                    reused.RevokedAtUtc = now;
                    reused.RevokedReason = SessionRevocationReason.ReuseDetected;
                    await db.SaveChangesAsync(cancellationToken);
                }

                await auditWriter.WriteAsync(
                    AuditActions.SecurityAlert,
                    SessionEntityType,
                    reused.Id.ToString(),
                    new { reason = "refresh-token-reuse", subjectId = reused.SubjectId },
                    reused.TenantId ?? Guid.Empty,
                    reused.SubjectId,
                    cancellationToken);
            }

            return new RefreshResult(RefreshStatus.Rejected, null, null);
        }

        if (session.IsRevoked)
        {
            return new RefreshResult(RefreshStatus.Rejected, null, null);
        }

        if (now >= session.AbsoluteExpiryUtc)
        {
            await ExpireAsync(session, SessionRevocationReason.AbsoluteExpired, now, cancellationToken);
            return new RefreshResult(RefreshStatus.Rejected, null, null);
        }

        if (now >= session.LastActivityAtUtc.AddMinutes(authOptions.Value.SessionIdleTimeoutMinutes))
        {
            await ExpireAsync(session, SessionRevocationReason.IdleExpired, now, cancellationToken);
            return new RefreshResult(RefreshStatus.Rejected, null, null);
        }

        var newToken = GenerateRefreshToken();
        session.PriorRefreshTokenHash = session.RefreshTokenHash;
        session.RefreshTokenHash = Hash(newToken);
        session.LastActivityAtUtc = now;
        await db.SaveChangesAsync(cancellationToken);

        return new RefreshResult(
            RefreshStatus.Rotated,
            new SessionSubject(session.SubjectType, session.SubjectId, session.TenantId),
            new SessionTicket(session.Id, newToken, session.AbsoluteExpiryUtc));
    }

    public async Task RevokeAsync(Guid sessionId, SessionRevocationReason reason, CancellationToken cancellationToken = default)
    {
        var session = await db.Sessions.FirstOrDefaultAsync(s => s.Id == sessionId, cancellationToken);
        if (session is null || session.IsRevoked)
        {
            return;
        }

        session.RevokedAtUtc = clock.UtcNow;
        session.RevokedReason = reason;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RevokeAllForSubjectAsync(
        SessionSubjectType subjectType,
        Guid subjectId,
        SessionRevocationReason reason,
        CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var sessions = await db.Sessions
            .Where(s => s.SubjectType == subjectType && s.SubjectId == subjectId && s.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var session in sessions)
        {
            session.RevokedAtUtc = now;
            session.RevokedReason = reason;
        }

        if (sessions.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task ExpireAsync(Session session, SessionRevocationReason reason, DateTime now, CancellationToken cancellationToken)
    {
        session.RevokedAtUtc = now;
        session.RevokedReason = reason;
        await db.SaveChangesAsync(cancellationToken);

        await auditWriter.WriteAsync(
            AuditActions.SessionExpired,
            SessionEntityType,
            session.Id.ToString(),
            new { reason = reason.ToString(), subjectId = session.SubjectId },
            session.TenantId ?? Guid.Empty,
            session.SubjectId,
            cancellationToken);
    }

    private static string GenerateRefreshToken()
        => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    private static string Hash(string token)
        => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string? Truncate(string? value, int maxLength)
        => value is null || value.Length <= maxLength ? value : value[..maxLength];
}
