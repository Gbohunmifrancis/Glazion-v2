using System.Security.Claims;
using Glazion.Domain.Common;
using Glazion.Domain.Errors;
using Microsoft.AspNetCore.Mvc;

namespace Glazion.Api.Common;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected Guid CurrentUserId =>
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new UnauthorizedAccessException("User ID not found in token."));

    protected bool IsAdmin => User.IsInRole("Admin");

    /// <summary>
    /// Maps a <see cref="Result{T}"/> to an appropriate HTTP action result.
    /// Success -> 200 OK with value.
    /// Failure -> mapped HTTP status based on error code.
    /// </summary>
    protected ActionResult<T> ToActionResult<T>(Result<T> result)
    {
        if (result.IsSuccess) return Ok(result.Value);
        return MapError<T>(result.Error!);
    }

    protected IActionResult ToResult<T>(Result<T> result)
    {
        if (result.IsSuccess) return NoContent();
        return (IActionResult)MapError<T>(result.Error!).Result!;
    }

    private ActionResult<T> MapError<T>(DomainError error) =>
        error.Code switch
        {
            var c when c.EndsWith("not_found") => NotFound(Problem(error)),
            var c when c.EndsWith("conflict") || c.EndsWith("invalid_state") || c.EndsWith("already_revoked") => Conflict(Problem(error)),
            var c when c.EndsWith("invalid_credentials") || c.EndsWith("unauthorized") => Unauthorized(Problem(error)),
            var c when c.EndsWith("not_active") => StatusCode(StatusCodes.Status403Forbidden, Problem(error)),
            _ => BadRequest(Problem(error))
        };

    private static ProblemDetails Problem(DomainError error) => new()
    {
        Title = error.Message,
        Extensions = { ["error_code"] = error.Code }
    };
}
