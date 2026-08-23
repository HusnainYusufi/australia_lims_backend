using PracticePlatform.Application.Tenancy;

namespace PracticePlatform.Api.Endpoints;

public static class TenantEndpoints
{
    public static IEndpointRouteBuilder MapTenantEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/admin/tenants")
            .WithTags("Tenants")
            // TODO(FR-IAM-01, Day 5): replace with a platform-administrator policy
            // the moment local authentication ships. Tracked as a Week 1 exit item.
            .AllowAnonymous();

        group.MapPost("/", async (CreateTenantRequest request, TenantService service, CancellationToken cancellationToken) =>
        {
            var tenant = await service.CreateAsync(request, cancellationToken);
            return Results.Created($"/api/v1/admin/tenants/{tenant.Id}", tenant);
        });

        group.MapGet("/", async (TenantService service, CancellationToken cancellationToken)
            => Results.Ok(await service.ListAsync(cancellationToken)));

        group.MapGet("/{id:guid}", async (Guid id, TenantService service, CancellationToken cancellationToken)
            => Results.Ok(await service.GetAsync(id, cancellationToken)));

        return app;
    }
}
