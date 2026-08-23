namespace PracticePlatform.Domain.Common;

/// <summary>
/// Clinically significant records are never physically deleted through the
/// normal path (FR-PLAT-10). Deletes are converted to soft deletes by the
/// data-access layer; hard deletion exists only as a privileged, audited
/// operation delivered in a later stage.
/// </summary>
public interface ISoftDeletable
{
    DateTime? DeletedAtUtc { get; set; }

    Guid? DeletedByUserId { get; set; }
}
