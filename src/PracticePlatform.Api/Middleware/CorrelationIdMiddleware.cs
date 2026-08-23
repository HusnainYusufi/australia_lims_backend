using System.Text.RegularExpressions;
using Serilog.Context;

namespace PracticePlatform.Api.Middleware;

/// <summary>
/// Ensures every request carries a correlation id (NFR-OPS-01). The id is
/// echoed on the response, pushed into the structured-log context and recorded
/// on every audit event written during the request.
/// </summary>
public sealed partial class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-ID";
    public const string ItemKey = "CorrelationId";

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var incoming = context.Request.Headers[HeaderName].ToString();
        var correlationId = SafeIdPattern().IsMatch(incoming)
            ? incoming
            : Guid.CreateVersion7().ToString("N");

        context.Items[ItemKey] = correlationId;
        context.Response.Headers[HeaderName] = correlationId;

        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await next(context);
        }
    }

    // Only accept well-formed client-supplied ids; anything else is replaced.
    [GeneratedRegex("^[A-Za-z0-9-]{8,64}$")]
    private static partial Regex SafeIdPattern();
}
