using PracticePlatform.Infrastructure.Tenancy;

namespace PracticePlatform.Api.Middleware;

/// <summary>
/// Resolves the tenant for the request. The authoritative source is the
/// authenticated principal's tenant_id claim. In Development ONLY, an
/// X-Tenant-Id header is accepted so tenant-scoped APIs can be exercised
/// before the authentication module (Day 5 scope) ships.
/// </summary>
public sealed class TenantResolutionMiddleware(RequestDelegate next)
{
    public const string TenantClaim = "tenant_id";
    public const string DevelopmentHeader = "X-Tenant-Id";

    public async Task InvokeAsync(HttpContext context, TenantContext tenantContext, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(tenantContext);
        ArgumentNullException.ThrowIfNull(environment);

        var claim = context.User.FindFirst(TenantClaim)?.Value;
        if (claim is not null && Guid.TryParse(claim, out var claimTenantId))
        {
            tenantContext.SetTenant(claimTenantId);
        }
        else if (environment.IsDevelopment()
            && Guid.TryParse(context.Request.Headers[DevelopmentHeader], out var headerTenantId))
        {
            tenantContext.SetTenant(headerTenantId);
        }

        await next(context);
    }
}
