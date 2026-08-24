using Microsoft.AspNetCore.Mvc;
using PracticePlatform.Application.Auth;

namespace PracticePlatform.Api.Middleware;

/// <summary>
/// The server-side session is the source of truth for authentication state
/// (DD-001 decision #5). A structurally valid JWT is not enough: the session
/// it references must be live, inside its idle and absolute windows, and not
/// revoked — so forced logout and timeouts take effect immediately.
///
/// Also enforces the password-change gate: while an account must change its
/// password, only the auth surface is reachable.
/// </summary>
public sealed class SessionValidationMiddleware(RequestDelegate next)
{
    private static readonly PathString AuthPathPrefix = new("/api/v1/auth");

    public async Task InvokeAsync(HttpContext context, ISessionService sessionService)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(sessionService);

        if (context.User.Identity?.IsAuthenticated == true)
        {
            var sidClaim = context.User.FindFirst(AuthClaims.SessionId)?.Value;
            if (!Guid.TryParse(sidClaim, out var sessionId))
            {
                await RejectAsync(context, StatusCodes.Status401Unauthorized, "Invalid session.");
                return;
            }

            var status = await sessionService.ValidateAndTouchAsync(sessionId, context.RequestAborted);
            if (status != SessionCheckStatus.Valid)
            {
                await RejectAsync(context, StatusCodes.Status401Unauthorized, "Session expired or revoked.");
                return;
            }

            if (context.User.HasClaim(AuthClaims.MustChangePassword, "true")
                && !context.Request.Path.StartsWithSegments(AuthPathPrefix))
            {
                await RejectAsync(context, StatusCodes.Status403Forbidden, "Password change required.");
                return;
            }
        }

        await next(context);
    }

    private static Task RejectAsync(HttpContext context, int status, string title)
    {
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(
            new ProblemDetails { Status = status, Title = title },
            context.RequestAborted);
    }
}
