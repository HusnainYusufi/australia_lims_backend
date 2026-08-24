namespace PracticePlatform.Application.Common;

/// <summary>
/// Every authentication failure — unknown tenant, unknown user, wrong
/// password, locked account, disabled account, dead session — maps to the
/// same HTTP 401 with the same body, so responses reveal nothing about which
/// part failed (DD-001 §5, anti-enumeration).
/// </summary>
public class AuthenticationFailedException : Exception
{
    public const string UniformTitle = "Invalid credentials.";

    public AuthenticationFailedException()
        : base(UniformTitle)
    {
    }

    public AuthenticationFailedException(string message)
        : base(message)
    {
    }

    public AuthenticationFailedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
