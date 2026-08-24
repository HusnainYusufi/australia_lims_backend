using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PracticePlatform.Application.Abstractions;
using PracticePlatform.Application.Auth;
using PracticePlatform.Application.Tenancy;
using PracticePlatform.Domain.Identity;
using PracticePlatform.Infrastructure.Auditing;
using PracticePlatform.Infrastructure.Auth;
using PracticePlatform.Infrastructure.Identity;
using PracticePlatform.Infrastructure.Persistence;
using PracticePlatform.Infrastructure.Repositories;
using PracticePlatform.Infrastructure.Tenancy;
using PracticePlatform.Infrastructure.Time;

namespace PracticePlatform.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        bool isDevelopment)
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
        services.AddScoped<ITenantContextSetter>(sp => sp.GetRequiredService<TenantContext>());
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<PlatformDbContext>());
        services.AddScoped<ITenantRepository, TenantRepository>();

        // Authentication policy — a misconfigured policy fails the boot (DD-001 §6).
        services.AddOptions<AuthOptions>()
            .Bind(configuration.GetSection(AuthOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        AddJwtSigning(services, configuration, isDevelopment);
        AddIdentity(services);

        services.AddScoped<IIdentityRepository, IdentityRepository>();
        services.AddScoped<ISessionService, SessionService>();
        services.AddScoped<IAuditWriter, AuditWriter>();
        services.AddSingleton<ITokenService, JwtTokenService>();

        return services;
    }

    private static void AddJwtSigning(IServiceCollection services, IConfiguration configuration, bool isDevelopment)
    {
        var issuer = configuration["Jwt:Issuer"] ?? "practice-platform";
        var audience = configuration["Jwt:Audience"] ?? "practice-platform";
        var signingKey = configuration["Jwt:SigningKey"];
        if (string.IsNullOrWhiteSpace(signingKey))
        {
            if (!isDevelopment)
            {
                throw new InvalidOperationException(
                    "Jwt:SigningKey is not configured. Provide it from a managed secret store — never from source or config files.");
            }

            // Development only: ephemeral key, regenerated on every start.
            signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        }

        services.AddSingleton(new JwtSigningKeyProvider(Convert.FromBase64String(signingKey), issuer, audience));
    }

    /// <summary>
    /// ASP.NET Core Identity as a library (DD-001 decision #4): UserManager +
    /// PasswordHasher + lockout + security stamps over our own stores. No
    /// IdentityDbContext, no Identity roles, no SignInManager.
    /// </summary>
    private static void AddIdentity(IServiceCollection services)
    {
        services.AddOptions<IdentityOptions>()
            .Configure<IOptions<AuthOptions>>((identity, auth) =>
            {
                // Length over composition (ASVS L2 / NIST 800-63B).
                identity.Password.RequiredLength = auth.Value.PasswordMinLength;
                identity.Password.RequireDigit = false;
                identity.Password.RequireLowercase = false;
                identity.Password.RequireUppercase = false;
                identity.Password.RequireNonAlphanumeric = false;
                identity.Password.RequiredUniqueChars = 1;

                identity.Lockout.AllowedForNewUsers = true;
                identity.Lockout.MaxFailedAccessAttempts = auth.Value.MaxFailedLoginAttempts;
                identity.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(auth.Value.LockoutMinutes);
            });

        // PBKDF2-HMAC-SHA512 (Identity v3 format) at OWASP-current iterations;
        // the versioned format rehashes existing credentials on login when the
        // work factor is raised later.
        services.AddOptions<PasswordHasherOptions>()
            .Configure<IOptions<AuthOptions>>((hasher, auth) => hasher.IterationCount = auth.Value.PasswordHashIterations);

        services.AddIdentityCore<User>()
            .AddUserStore<CredentialStore<User>>();
        services.AddIdentityCore<PlatformOperator>()
            .AddUserStore<CredentialStore<PlatformOperator>>();
    }
}
