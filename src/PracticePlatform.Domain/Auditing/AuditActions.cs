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
    public const string Logout = "Logout";

    /// <summary>An account was locked after repeated failed attempts (FR-IAM-01).</summary>
    public const string Lockout = "Lockout";

    /// <summary>A session ended by idle or absolute timeout (FR-IAM-07).</summary>
    public const string SessionExpired = "SessionExpired";

    /// <summary>A security-relevant anomaly, e.g. refresh-token reuse (DD-001 §5).</summary>
    public const string SecurityAlert = "SecurityAlert";

    public const string PasswordChanged = "PasswordChanged";
    public const string PermissionChange = "PermissionChange";
}
