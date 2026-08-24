using PracticePlatform.Application.Tenancy;

namespace PracticePlatform.Api.Endpoints;

public static class TenantEndpoints
{
    public static IEndpointRouteBuilder MapTenantEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/admin/tenants")
            .WithTags("Tenants")
            // Tenant provisioning is a SaaS-operator function (DD-001 decision #3).
            .RequireAuthorization(AuthorizationPolicies.PlatformOperator);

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
