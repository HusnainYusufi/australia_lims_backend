namespace PracticePlatform.Application.Abstractions;

/// <summary>Who and where the current request came from; consumed by the audit pipeline (NFR-AUD-02).</summary>
public interface IRequestContext
{
    Guid? UserId { get; }

    string? CorrelationId { get; }

    string? IpAddress { get; }

    string? UserAgent { get; }
}
