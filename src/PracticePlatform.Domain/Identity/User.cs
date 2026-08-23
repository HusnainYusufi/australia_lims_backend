using PracticePlatform.Domain.Common;

namespace PracticePlatform.Domain.Identity;

/// <summary>
/// A local user account (FR-IAM-01). Credential material (password hash, MFA
/// secret) is never included in audit payloads or logs — the persistence layer
/// redacts these properties by name.
/// </summary>
public sealed class User : AuditableEntity, ITenantScoped, ISoftDeletable
{
    public Guid TenantId { get; set; }

    public required string Email { get; set; }

    public required string GivenName { get; set; }

    public required string FamilyName { get; set; }

    public UserStatus Status { get; set; } = UserStatus.Active;

    /// <summary>Set by the authentication module (Day 5 scope). Always a strong adaptive hash, never a raw credential.</summary>
    public string? PasswordHash { get; set; }

    public bool MfaEnabled { get; set; }

    /// <summary>Encrypted TOTP secret (FR-IAM-02). Populated when MFA enrolment ships.</summary>
    public string? MfaSecret { get; set; }

    public int FailedLoginAttempts { get; set; }

    public DateTime? LockoutEndUtc { get; set; }

    public DateTime? DeletedAtUtc { get; set; }

    public Guid? DeletedByUserId { get; set; }

    /// <summary>A user may hold different roles at different locations (FR-IAM-06).</summary>
    public ICollection<UserLocationRole> LocationRoles { get; } = [];
}
