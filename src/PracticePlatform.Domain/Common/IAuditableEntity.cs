namespace PracticePlatform.Domain.Common;

/// <summary>Creation/modification stamps, populated by the data-access layer on every save.</summary>
public interface IAuditableEntity
{
    DateTime CreatedAtUtc { get; set; }

    Guid? CreatedByUserId { get; set; }

    DateTime? ModifiedAtUtc { get; set; }

    Guid? ModifiedByUserId { get; set; }
}
