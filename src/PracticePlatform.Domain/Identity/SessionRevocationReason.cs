namespace PracticePlatform.Domain.Identity;

public enum SessionRevocationReason
{
    Logout,

    /// <summary>A superseded refresh token was replayed — treated as theft (DD-001 §5).</summary>
    ReuseDetected,

    /// <summary>All sessions are revoked when the subject's credentials change.</summary>
    PasswordChanged,

    IdleExpired,

    AbsoluteExpired,

    /// <summary>Forced logout by an administrator.</summary>
    Admin,
}
