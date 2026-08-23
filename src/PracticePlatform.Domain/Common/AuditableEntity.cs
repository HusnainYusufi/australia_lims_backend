namespace PracticePlatform.Domain.Common;

public abstract class AuditableEntity : Entity, IAuditableEntity
{
    public DateTime CreatedAtUtc { get; set; }

    public Guid? CreatedByUserId { get; set; }

    public DateTime? ModifiedAtUtc { get; set; }

    public Guid? ModifiedByUserId { get; set; }
}
