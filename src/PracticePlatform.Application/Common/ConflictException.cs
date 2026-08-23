namespace PracticePlatform.Application.Common;

/// <summary>Mapped to HTTP 409 at the API boundary.</summary>
public class ConflictException : Exception
{
    public ConflictException()
    {
    }

    public ConflictException(string message)
        : base(message)
    {
    }

    public ConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
