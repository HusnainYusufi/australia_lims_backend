namespace PracticePlatform.Domain.Identity;

/// <summary>The standard general-practice role set (FR-IAM-04). Persisted as text.</summary>
public enum PracticeRole
{
    GeneralPractitioner,
    Nurse,
    Receptionist,
    PracticeManager,
    PracticeOwner,
    Administrator,
    ReadOnly,
    Auditor,
}
