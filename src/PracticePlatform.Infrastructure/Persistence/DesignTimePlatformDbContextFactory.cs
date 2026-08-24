using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using PracticePlatform.Application.Abstractions;
using PracticePlatform.Infrastructure.Time;

namespace PracticePlatform.Infrastructure.Persistence;

/// <summary>
/// Used only by `dotnet ef` tooling to create migrations. The connection
/// string comes from PMS_CONNECTION_STRING, falling back to the local docker
/// compose database (synthetic dev credentials only — NFR-SEC-11).
/// </summary>
internal sealed class DesignTimePlatformDbContextFactory : IDesignTimeDbContextFactory<PlatformDbContext>
{
    public PlatformDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("PMS_CONNECTION_STRING")
            ?? "Host=localhost;Port=5432;Database=pms_dev;Username=pms_dev;Password=pms_dev_password";

        var options = new DbContextOptionsBuilder<PlatformDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options;

        return new PlatformDbContext(options, new DesignTimeTenantContext(), new DesignTimeRequestContext(), new SystemClock());
    }

    private sealed class DesignTimeTenantContext : ITenantContext
    {
        public Guid? TenantId => null;
    }

    private sealed class DesignTimeRequestContext : IRequestContext
    {
        public Guid? UserId => null;

        public string? CorrelationId => null;

        public string? IpAddress => null;

        public string? UserAgent => null;
    }
}
