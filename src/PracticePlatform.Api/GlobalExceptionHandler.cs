using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using PracticePlatform.Api.Middleware;
using PracticePlatform.Application.Common;
using PracticePlatform.Domain.Common;

namespace PracticePlatform.Api;

/// <summary>
/// Maps exceptions to RFC 9457 problem responses. Unexpected errors return a
/// generic message only — internal detail is logged with the correlation id,
/// never sent to the client (NFR-SEC-12).
/// </summary>
public sealed partial class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        var correlationId = httpContext.Items[CorrelationIdMiddleware.ItemKey] as string;

        int status;
        string title;
        object? errors = null;

        switch (exception)
        {
            // Uniform body for every authentication failure (anti-enumeration, DD-001 §5).
            case AuthenticationFailedException:
                status = StatusCodes.Status401Unauthorized;
                title = AuthenticationFailedException.UniformTitle;
                break;

            case ValidationException validationException:
                status = StatusCodes.Status400BadRequest;
                title = "Validation failed.";
                errors = validationException.Errors
                    .Select(e => new { field = e.PropertyName, message = e.ErrorMessage })
                    .ToArray();
                break;

            case DomainException:
                status = StatusCodes.Status400BadRequest;
                title = exception.Message;
                break;

            case NotFoundException:
                status = StatusCodes.Status404NotFound;
                title = exception.Message;
                break;

            case ConflictException:
                status = StatusCodes.Status409Conflict;
                title = exception.Message;
                break;

            default:
                status = StatusCodes.Status500InternalServerError;
                title = "An unexpected error occurred.";
                break;
        }

        if (status == StatusCodes.Status500InternalServerError)
        {
            Log.UnhandledException(logger, httpContext.Request.Method, httpContext.Request.Path, correlationId, exception);
        }
        else
        {
            Log.RequestRejected(logger, status, httpContext.Request.Method, httpContext.Request.Path, correlationId, title);
        }

        httpContext.Response.StatusCode = status;

        var problemDetails = new ProblemDetails { Status = status, Title = title };
        problemDetails.Extensions["correlationId"] = correlationId;
        if (errors is not null)
        {
            problemDetails.Extensions["errors"] = errors;
        }

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails,
            Exception = exception,
        });
    }

    private static partial class Log
    {
        [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception for {Method} {Path} ({CorrelationId})")]
        public static partial void UnhandledException(ILogger logger, string method, PathString path, string? correlationId, Exception exception);

        [LoggerMessage(Level = LogLevel.Warning, Message = "Request rejected with {Status} for {Method} {Path} ({CorrelationId}): {Title}")]
        public static partial void RequestRejected(ILogger logger, int status, string method, PathString path, string? correlationId, string title);
    }
}
