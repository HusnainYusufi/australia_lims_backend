using PracticePlatform.Domain.Common;

namespace PracticePlatform.Domain.Organisations;

public sealed class Room : AuditableEntity, ITenantScoped, ISoftDeletable
{
    public Guid TenantId { get; set; }

    public Guid PracticeLocationId { get; set; }

    public required string Name { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime? DeletedAtUtc { get; set; }

    public Guid? DeletedByUserId { get; set; }
}
