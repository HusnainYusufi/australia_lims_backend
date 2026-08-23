using PracticePlatform.Application.Abstractions;

namespace PracticePlatform.Infrastructure.Time;

public sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}
