using PracticePlatform.Domain.Common;

namespace PracticePlatform.Domain.Identity;

/// <summary>
/// A SaaS-operator account (DD-001 decision #3). Operators provision tenants
/// and run the platform; they are deliberately NOT tenant-scoped and carry no
/// tenant claim — so tenant-scoped data is invisible to them by the deny-by-
/// default filters. Email is globally unique for operators.
/// </summary>
public sealed class PlatformOperator : AuditableEntity, ISoftDeletable, ICredentialAccount
{
    public required string Email { get; set; }

    public string NormalizedEmail { get; set; } = string.Empty;

    public required string GivenName { get; set; }

    public required string FamilyName { get; set; }

    public UserStatus Status { get; set; } = UserStatus.Active;

    public string? PasswordHash { get; set; }

    public string SecurityStamp { get; set; } = string.Empty;

    public bool MustChangePassword { get; set; }

    public DateTime? PasswordChangedAtUtc { get; set; }

    public int FailedLoginAttempts { get; set; }

    public DateTime? LockoutEndUtc { get; set; }

    public DateTime? DeletedAtUtc { get; set; }

    public Guid? DeletedByUserId { get; set; }
}
