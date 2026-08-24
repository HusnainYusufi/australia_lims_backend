using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using PracticePlatform.Application.Auth;
using PracticePlatform.Domain.Identity;

namespace PracticePlatform.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/auth").WithTags("Auth");

        group.MapPost("/login", async (LoginRequest request, AuthService authService, CancellationToken cancellationToken)
            => Results.Ok(await authService.LoginAsync(request, cancellationToken)))
            .AllowAnonymous()
            .RequireRateLimiting("auth");

        group.MapPost("/refresh", async (RefreshRequest request, AuthService authService, CancellationToken cancellationToken)
            => Results.Ok(await authService.RefreshAsync(request, cancellationToken)))
            .AllowAnonymous()
            .RequireRateLimiting("auth");

        group.MapPost("/logout", async (ClaimsPrincipal principal, AuthService authService, CancellationToken cancellationToken) =>
        {
            var (subjectId, _, tenantId, sessionId) = ReadPrincipal(principal);
            await authService.LogoutAsync(sessionId, subjectId, tenantId, cancellationToken);
            return Results.NoContent();
        });

        group.MapPost("/change-password", async (
            ChangePasswordRequest request,
            ClaimsPrincipal principal,
            AuthService authService,
            CancellationToken cancellationToken) =>
        {
            var (subjectId, subjectType, _, _) = ReadPrincipal(principal);
            await authService.ChangePasswordAsync(subjectType, subjectId, request, cancellationToken);
            // All sessions are revoked; the client signs in again with the new password.
            return Results.NoContent();
        })
            .RequireRateLimiting("auth");

        group.MapGet("/me", (ClaimsPrincipal principal) =>
        {
            var (subjectId, subjectType, tenantId, sessionId) = ReadPrincipal(principal);
            return Results.Ok(new
            {
                id = subjectId,
                email = principal.FindFirst(JwtRegisteredClaimNames.Email)?.Value,
                name = principal.FindFirst(JwtRegisteredClaimNames.Name)?.Value,
                scope = subjectType == SessionSubjectType.PlatformOperator ? AuthScopes.Platform : AuthScopes.Tenant,
                tenantId,
                sessionId,
                mustChangePassword = principal.HasClaim(AuthClaims.MustChangePassword, "true"),
            });
        });

        return app;
    }

    private static (Guid SubjectId, SessionSubjectType SubjectType, Guid? TenantId, Guid SessionId) ReadPrincipal(ClaimsPrincipal principal)
    {
        var subject = principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
            ?? principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var subjectId = Guid.Parse(subject!);
        var sessionId = Guid.Parse(principal.FindFirst(AuthClaims.SessionId)!.Value);
        var scope = principal.FindFirst(AuthClaims.Scope)?.Value;
        Guid? tenantId = Guid.TryParse(principal.FindFirst(AuthClaims.TenantId)?.Value, out var t) ? t : null;
        var subjectType = scope == AuthScopes.Platform
            ? SessionSubjectType.PlatformOperator
            : SessionSubjectType.TenantUser;
        return (subjectId, subjectType, tenantId, sessionId);
    }
}
