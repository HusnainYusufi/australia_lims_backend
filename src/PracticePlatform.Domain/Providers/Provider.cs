using PracticePlatform.Domain.Common;

namespace PracticePlatform.Domain.Providers;

/// <summary>
/// A clinician/provider profile (FR-ORG-04): AHPRA registration, HPI-I and
/// prescriber number are held here; Medicare provider numbers are held per
/// practice location on <see cref="ProviderLocation"/> because Australian
/// billing requires a distinct provider number at each location.
/// </summary>
public sealed class Provider : AuditableEntity, ITenantScoped, ISoftDeletable
{
    public Guid TenantId { get; set; }

    public required string GivenName { get; set; }

    public required string FamilyName { get; set; }

    public string? AhpraNumber { get; set; }

    public DateOnly? AhpraRegistrationExpiry { get; set; }

    /// <summary>Healthcare Provider Identifier – Individual. Verified against the HI Service in Track B.</summary>
    public string? HpiI { get; set; }

    public string? PrescriberNumber { get; set; }

    public string? Specialty { get; set; }

    public DateTime? DeletedAtUtc { get; set; }

    public Guid? DeletedByUserId { get; set; }

    public ICollection<ProviderLocation> Locations { get; } = [];
}
