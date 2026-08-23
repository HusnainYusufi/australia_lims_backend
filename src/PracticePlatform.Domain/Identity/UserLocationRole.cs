using PracticePlatform.Domain.Common;

namespace PracticePlatform.Domain.Identity;

/// <summary>Role assignment scoped to a practice location (FR-IAM-06).</summary>
public sealed class UserLocationRole : AuditableEntity, ITenantScoped
{
    public Guid TenantId { get; set; }

    public Guid UserId { get; set; }

    public Guid PracticeLocationId { get; set; }

    public PracticeRole Role { get; set; }
}
