using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PracticePlatform.Application.Abstractions;
using PracticePlatform.Application.Tenancy;
using PracticePlatform.Infrastructure.Persistence;
using PracticePlatform.Infrastructure.Repositories;
using PracticePlatform.Infrastructure.Tenancy;
using PracticePlatform.Infrastructure.Time;

namespace PracticePlatform.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Platform");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:Platform is not configured. Supply it via environment variables or a managed "
                + "secret store (AWS Secrets Manager in ap-southeast-2) — never commit credentials (NFR-SEC-02).");
        }

        services.AddDbContext<PlatformDbContext>(options => options
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention());

        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<PlatformDbContext>());
        services.AddScoped<ITenantRepository, TenantRepository>();

        return services;
    }
}
