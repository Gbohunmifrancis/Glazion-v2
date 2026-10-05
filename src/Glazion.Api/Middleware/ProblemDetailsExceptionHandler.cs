using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Glazion.Api.Middleware;

/// <summary>
/// Translates unhandled exceptions to RFC 7807 ProblemDetails.
/// </summary>
public sealed class ProblemDetailsExceptionHandler(IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title, errorCode) = exception switch
        {
            ValidationException => (StatusCodes.Status422UnprocessableEntity, "Validation failed.", "validation_error"),
            UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, "Unauthorized.", "unauthorized"),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred.", "internal_error")
        };

        httpContext.Response.StatusCode = statusCode;

        var extensions = new Dictionary<string, object?> { ["error_code"] = errorCode };

        if (exception is ValidationException ve)
            extensions["errors"] = ve.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(e => e.ErrorMessage).ToArray());

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = statusCode,
                Title = title,
                Extensions = extensions
            }
        });
    }
}
