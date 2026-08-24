using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using PracticePlatform.Api.Middleware;
using PracticePlatform.Application.Abstractions;

namespace PracticePlatform.Api.Services;

/// <summary>Surfaces the current HTTP request's identity, correlation id and source address to the audit pipeline.</summary>
public sealed class HttpRequestContext(IHttpContextAccessor accessor) : IRequestContext
{
    public Guid? UserId
    {
        get
        {
            var value = accessor.HttpContext?.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                ?? accessor.HttpContext?.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public string? CorrelationId
        => accessor.HttpContext?.Items[CorrelationIdMiddleware.ItemKey] as string;

    public string? IpAddress
        => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? UserAgent
        => accessor.HttpContext?.Request.Headers.UserAgent.ToString() is { Length: > 0 } agent ? agent : null;
}
