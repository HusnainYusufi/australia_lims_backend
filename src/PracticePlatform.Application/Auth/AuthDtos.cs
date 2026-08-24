namespace PracticePlatform.Application.Auth;

/// <summary>Tenant users supply their practice's tenant code; platform operators omit it (DD-001 decision #1/#3).</summary>
public sealed record LoginRequest(string? TenantCode, string Email, string Password);

public sealed record RefreshRequest(string RefreshToken);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record AuthUserInfo(
    Guid Id,
    string Email,
    string GivenName,
    string FamilyName,
    string Scope,
    Guid? TenantId);

public sealed record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    string RefreshToken,
    bool MustChangePassword,
    AuthUserInfo User);
