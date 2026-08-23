namespace PracticePlatform.Domain.Auditing;

/// <summary>Audit action vocabulary (FR-IAM-11). Kept as strings so the store never needs migrating when actions are added.</summary>
public static class AuditActions
{
    public const string Create = "Create";
    public const string Amend = "Amend";

    /// <summary>Soft delete through the normal path (FR-PLAT-10).</summary>
    public const string Delete = "Delete";

    /// <summary>Physical removal via the privileged path only.</summary>
    public const string HardDelete = "HardDelete";

    /// <summary>Record access; written by the application layer for patient-data views (NFR-AUD-02).</summary>
    public const string View = "View";

    public const string Login = "Login";
    public const string LoginFailed = "LoginFailed";
    public const string PermissionChange = "PermissionChange";
}
