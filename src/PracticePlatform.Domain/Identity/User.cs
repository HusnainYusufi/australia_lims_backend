using PracticePlatform.Domain.Common;

namespace PracticePlatform.Domain.Identity;

/// <summary>
/// A local tenant user account (FR-IAM-01). Email is unique per tenant, not
/// globally — the same person may hold accounts at unrelated practices.
/// Credential material (password hash, MFA secret, security stamp) is never
/// included in audit payloads or logs — the persistence layer redacts these
/// properties by name.
/// </summary>
public sealed class User : AuditableEntity, ITenantScoped, ISoftDeletable, ICredentialAccount
{
    public Guid TenantId { get; set; }

    public required string Email { get; set; }

    public string NormalizedEmail { get; set; } = string.Empty;

    public required string GivenName { get; set; }

    public required string FamilyName { get; set; }

    public UserStatus Status { get; set; } = UserStatus.Active;

    /// <summary>Always a versioned adaptive hash (Identity PasswordHasher v3), never a raw credential.</summary>
    public string? PasswordHash { get; set; }

    public string SecurityStamp { get; set; } = string.Empty;

    public bool MustChangePassword { get; set; }

    public DateTime? PasswordChangedAtUtc { get; set; }

    public bool MfaEnabled { get; set; }

    /// <summary>Encrypted TOTP secret (FR-IAM-02). Populated when MFA enrolment ships (DD-002).</summary>
    public string? MfaSecret { get; set; }

    public int FailedLoginAttempts { get; set; }

    public DateTime? LockoutEndUtc { get; set; }

    public DateTime? DeletedAtUtc { get; set; }

    public Guid? DeletedByUserId { get; set; }

    /// <summary>A user may hold different roles at different locations (FR-IAM-06).</summary>
    public ICollection<UserLocationRole> LocationRoles { get; } = [];
}
