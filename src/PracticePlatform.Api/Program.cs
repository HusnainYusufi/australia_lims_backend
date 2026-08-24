using System.Globalization;
using System.Security.Cryptography;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using PracticePlatform.Api;
using PracticePlatform.Api.Endpoints;
using PracticePlatform.Api.Middleware;
using PracticePlatform.Api.Services;
using PracticePlatform.Application;
using PracticePlatform.Application.Abstractions;
using PracticePlatform.Application.Auth;
using PracticePlatform.Domain.Identity;
using PracticePlatform.Infrastructure;
using PracticePlatform.Infrastructure.Auth;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // Structured logging (NFR-OPS-01). Log content policy: correlation ids and
    // technical context only — never patient identifiers or clinical content.
    builder.Host.UseSerilog((context, services, configuration) => configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext());

    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
    builder.Services.AddOpenApi();
    builder.Services.AddHttpContextAccessor();

    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration, builder.Environment.IsDevelopment());
    builder.Services.AddScoped<IRequestContext, HttpRequestContext>();

    // Token validation shares its key/issuer/audience with token issuance via
    // JwtSigningKeyProvider (registered by AddInfrastructure), so the two can
    // never drift. MapInboundClaims=false keeps our claim names as issued.
    builder.Services
        .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer();
    builder.Services
        .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
        .Configure<JwtSigningKeyProvider>((options, keyProvider) =>
        {
            options.MapInboundClaims = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = keyProvider.Issuer,
                ValidateAudience = true,
                ValidAudience = keyProvider.Audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30),
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = keyProvider.Key,
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            };
        });

    // Deny by default: every endpoint requires an authenticated user unless it
    // explicitly opts out (health, version, login/refresh).
    builder.Services.AddAuthorization(options =>
    {
        options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
        options.AddPolicy(AuthorizationPolicies.PlatformOperator, policy =>
            policy.RequireClaim(AuthClaims.Scope, AuthScopes.Platform));
    });

    var globalRatePerMinute = builder.Configuration.GetValue("RateLimiting:GlobalPerMinute", 300);
    var authRatePerMinute = builder.Configuration.GetValue("RateLimiting:AuthPerMinute", 10);
    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    Window = TimeSpan.FromMinutes(1),
                    PermitLimit = globalRatePerMinute,
                    QueueLimit = 0,
                }));

        // Tighter window for credential-bearing endpoints (DD-001 §5).
        options.AddPolicy("auth", context =>
            RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    Window = TimeSpan.FromMinutes(1),
                    PermitLimit = authRatePerMinute,
                    QueueLimit = 0,
                }));
    });

    var connectionString = builder.Configuration.GetConnectionString("Platform")!;
    builder.Services.AddHealthChecks().AddNpgSql(connectionString, name: "postgres");

    var app = builder.Build();

    // One-time bootstrap: `dotnet run -- create-operator ops@example.com`
    // creates the first platform operator with a generated must-change password.
    if (args is ["create-operator", var operatorEmail])
    {
        return await CreatePlatformOperatorAsync(app.Services, operatorEmail);
    }

    app.UseExceptionHandler();
    app.UseSerilogRequestLogging();
    app.UseMiddleware<CorrelationIdMiddleware>();
    app.UseMiddleware<SecurityHeadersMiddleware>();

    if (!app.Environment.IsDevelopment())
    {
        app.UseHsts();
        app.UseHttpsRedirection();
    }

    app.UseRateLimiter();
    app.UseAuthentication();
    app.UseMiddleware<SessionValidationMiddleware>();
    app.UseMiddleware<TenantResolutionMiddleware>();
    app.UseAuthorization();

    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi().AllowAnonymous();
    }

    app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
    {
        Predicate = _ => false,
    }).AllowAnonymous();
    app.MapHealthChecks("/health/ready").AllowAnonymous();

    app.MapMetaEndpoints();
    app.MapAuthEndpoints();
    app.MapTenantEndpoints();

    await app.RunAsync();
    return 0;
}
catch (Exception ex)
{
    Log.Fatal(ex, "Host terminated unexpectedly");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

static async Task<int> CreatePlatformOperatorAsync(IServiceProvider services, string email)
{
    await using var scope = services.CreateAsyncScope();
    var operators = scope.ServiceProvider.GetRequiredService<UserManager<PlatformOperator>>();

    if (await operators.FindByNameAsync(email) is not null)
    {
        Log.Warning("A platform operator with that email already exists");
        return 1;
    }

    // Generated initial credential, printed exactly once; the account must
    // change it at first login before any other API surface is reachable.
    var initialPassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
    var op = new PlatformOperator
    {
        Email = email,
        GivenName = "Platform",
        FamilyName = "Operator",
        MustChangePassword = true,
    };

    var result = await operators.CreateAsync(op, initialPassword);
    if (!result.Succeeded)
    {
        Log.Error("Failed to create operator: {Errors}", string.Join("; ", result.Errors.Select(e => e.Description)));
        return 1;
    }

    Console.WriteLine($"Platform operator created: {email}");
    Console.WriteLine($"One-time initial password: {initialPassword}");
    Console.WriteLine("This password must be changed at first login and is not shown again.");
    return 0;
}

/// <summary>Exposed for integration and architecture tests.</summary>
public partial class Program;
