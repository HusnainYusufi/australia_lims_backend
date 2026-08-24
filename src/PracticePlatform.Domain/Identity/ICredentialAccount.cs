namespace PracticePlatform.Domain.Identity;

/// <summary>
/// Shared credential surface for anything that can authenticate (tenant users
/// and platform operators). One generic ASP.NET Core Identity store serves
/// both types through this contract (DD-001 §2).
/// </summary>
public interface ICredentialAccount
{
    Guid Id { get; }

    string Email { get; set; }

    /// <summary>Uppercase-normalised email used for lookups (Identity convention).</summary>
    string NormalizedEmail { get; set; }

    string? PasswordHash { get; set; }

    /// <summary>Rotated on every credential change; all sessions for the subject are revoked when it changes.</summary>
    string SecurityStamp { get; set; }

    int FailedLoginAttempts { get; set; }

    DateTime? LockoutEndUtc { get; set; }

    bool MustChangePassword { get; set; }

    DateTime? PasswordChangedAtUtc { get; set; }

    UserStatus Status { get; set; }
}
