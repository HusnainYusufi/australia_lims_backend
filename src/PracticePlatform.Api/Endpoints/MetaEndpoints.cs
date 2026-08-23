using System.Reflection;

namespace PracticePlatform.Api.Endpoints;

public static class MetaEndpoints
{
    /// <summary>Build version surfaced in the application per the QA-environment provisions (Section 2.1 of the baseline scope).</summary>
    public static IEndpointRouteBuilder MapMetaEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/meta/version", (IHostEnvironment environment) =>
        {
            var version = Assembly.GetExecutingAssembly()
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                ?? "unknown";
            return Results.Ok(new { version, environment = environment.EnvironmentName });
        })
        .WithTags("Meta")
        .AllowAnonymous();

        return app;
    }
}
