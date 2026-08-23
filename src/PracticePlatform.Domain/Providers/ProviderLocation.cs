using PracticePlatform.Domain.Common;

namespace PracticePlatform.Domain.Providers;

/// <summary>Links a provider to a practice location and carries the location-specific Medicare provider number (FR-ORG-04).</summary>
public sealed class ProviderLocation : AuditableEntity, ITenantScoped
{
    public Guid TenantId { get; set; }

    public Guid ProviderId { get; set; }

    public Guid PracticeLocationId { get; set; }

    public string? MedicareProviderNumber { get; set; }

    public bool IsPrimary { get; set; }
}
