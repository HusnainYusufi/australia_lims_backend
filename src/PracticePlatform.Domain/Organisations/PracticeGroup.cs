using PracticePlatform.Domain.Common;

namespace PracticePlatform.Domain.Organisations;

public sealed class PracticeGroup : AuditableEntity, ITenantScoped, ISoftDeletable
{
    public Guid TenantId { get; set; }

    public Guid OrganisationId { get; set; }

    public required string Name { get; set; }

    public DateTime? DeletedAtUtc { get; set; }

    public Guid? DeletedByUserId { get; set; }

    public ICollection<PracticeLocation> Locations { get; } = [];
}
