namespace PracticePlatform.Application.Abstractions;

/// <summary>Injectable time source so time-dependent behaviour is testable. All platform times are UTC (FR-PLAT-09).</summary>
public interface IClock
{
    DateTime UtcNow { get; }
}
