using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PracticePlatform.Application.Abstractions;
using PracticePlatform.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace PracticePlatform.IntegrationTests.Harness;

/// <summary>
/// Boots the real API pipeline against a throwaway PostgreSQL 17 container —
/// real migrations, real audit chain, real triggers. Shared per test
/// collection so the container starts once.
/// </summary>
public sealed class PlatformApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17").Build();

    /// <summary>Injectable time: tests advance <see cref="TestClock.Offset"/> to cross idle/absolute session windows.</summary>
    public TestClock Clock { get; } = new();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<PlatformDbContext>().Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Platform", _postgres.GetConnectionString());
        // The auth rate limit (10/min/IP) would throttle a test run's login volume.
        builder.UseSetting("RateLimiting:AuthPerMinute", "100000");
        builder.UseSetting("RateLimiting:GlobalPerMinute", "1000000");
        builder.ConfigureServices(services => services.Replace(ServiceDescriptor.Singleton<IClock>(Clock)));
    }
}

public sealed class TestClock : IClock
{
    public TimeSpan Offset { get; set; } = TimeSpan.Zero;

    public DateTime UtcNow => DateTime.UtcNow + Offset;
}

[CollectionDefinition(Name)]
public sealed class ApiTestGroup : ICollectionFixture<PlatformApiFactory>
{
    public const string Name = "api";
}
