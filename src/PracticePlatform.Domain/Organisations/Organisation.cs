using PracticePlatform.Domain.Common;

namespace PracticePlatform.Domain.Organisations;

/// <summary>Top of the practice hierarchy (FR-PLAT-02, FR-ORG-01): organisation → practice group → location → room.</summary>
public sealed class Organisation : AuditableEntity, ITenantScoped, ISoftDeletable
{
    public Guid TenantId { get; set; }

    public required string Name { get; set; }

    /// <summary>Australian Business Number. Format/checksum validation lands with FR-PAT-15 (Day 14 scope).</summary>
    public string? Abn { get; set; }

    /// <summary>Healthcare Provider Identifier – Organisation. Verified against the HI Service in Track B.</summary>
    public string? HpiO { get; set; }

    public string? Phone { get; set; }

    public string? Email { get; set; }

    public DateTime? DeletedAtUtc { get; set; }

    public Guid? DeletedByUserId { get; set; }

    public ICollection<PracticeGroup> PracticeGroups { get; } = [];
}
