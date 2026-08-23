using PracticePlatform.Domain.Common;

namespace PracticePlatform.Domain.Organisations;

/// <summary>
/// A physical practice location (FR-ORG-01). Carries the Medicare Minor ID and
/// its own HPI-O where the location is separately registered. Time zone is held
/// per location (FR-PLAT-09) — Australian offsets include half-hour zones and
/// states that do not observe daylight saving.
/// </summary>
public sealed class PracticeLocation : AuditableEntity, ITenantScoped, ISoftDeletable
{
    public Guid TenantId { get; set; }

    public Guid PracticeGroupId { get; set; }

    public required string Name { get; set; }

    /// <summary>Medicare Minor Customer ID used by Services Australia claiming channels.</summary>
    public string? MinorId { get; set; }

    public string? HpiO { get; set; }

    public string? AddressLine1 { get; set; }

    public string? AddressLine2 { get; set; }

    public string? Suburb { get; set; }

    public StateTerritory? State { get; set; }

    public string? Postcode { get; set; }

    public string? Phone { get; set; }

    public string? Email { get; set; }

    /// <summary>IANA time zone identifier, e.g. Australia/Sydney, Australia/Adelaide (+09:30), Australia/Brisbane (no DST).</summary>
    public string TimeZoneId { get; set; } = "Australia/Sydney";

    public DateTime? DeletedAtUtc { get; set; }

    public Guid? DeletedByUserId { get; set; }

    public ICollection<Room> Rooms { get; } = [];
}
