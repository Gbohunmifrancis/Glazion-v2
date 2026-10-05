using Glazion.Api.Common;
using Glazion.Application.Features.Auth.Commands.Login;
using Glazion.Application.Features.Auth.Commands.Logout;
using Glazion.Application.Features.Auth.Commands.Refresh;
using Glazion.Application.Features.Auth.Queries.GetCurrentUser;
using Glazion.Application.Features.Auth.DTOs;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Glazion.Api.Controllers.V2;

[Route("api/v2/auth")]
public sealed class AuthController(IMediator mediator) : ApiControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResult>> Login(
        [FromBody] LoginCommand command,
        CancellationToken cancellationToken)
    {
        var result = await mediator.Send(command, cancellationToken);
        return ToActionResult(result);
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthTokensResult>> Refresh(
        [FromBody] RefreshCommand command,
        CancellationToken cancellationToken)
    {
        var result = await mediator.Send(command, cancellationToken);
        return ToActionResult(result);
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await mediator.Send(new LogoutCommand(CurrentUserId), cancellationToken);
        return NoContent();
    }

    [HttpGet("/api/v2/me")]
    [Authorize]
    public async Task<ActionResult<CurrentUserDto>> Me(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetCurrentUserQuery(CurrentUserId), cancellationToken);
        return ToActionResult(result);
    }
}
