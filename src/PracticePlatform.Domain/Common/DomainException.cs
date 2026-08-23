namespace PracticePlatform.Domain.Common;

/// <summary>Raised when a domain invariant is violated. Mapped to HTTP 400 at the API boundary.</summary>
public class DomainException : Exception
{
    public DomainException()
    {
    }

    public DomainException(string message)
        : base(message)
    {
    }

    public DomainException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
