namespace PracticePlatform.Application.Auth;

public sealed record TokenSubject(
    Guid SubjectId,
    Guid SessionId,
    Guid? TenantId,
    string Scope,
    bool MustChangePassword,
    string Email,
    string DisplayName);

public sealed record AccessToken(string Token, DateTime ExpiresAtUtc);

/// <summary>Issues short-lived access JWTs carrying the session id (DD-001 decision #5).</summary>
public interface ITokenService
{
    AccessToken CreateAccessToken(TokenSubject subject);
}
