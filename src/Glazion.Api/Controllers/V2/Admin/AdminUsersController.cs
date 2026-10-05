using Glazion.Api.Common;
using Glazion.Application.Common;
using Glazion.Application.Features.Admin.Users.Commands.CreateUser;
using Glazion.Application.Features.Admin.Users.Commands.SetUserStatus;
using Glazion.Application.Features.Admin.Users.DTOs;
using Glazion.Application.Features.Admin.Users.Queries.GetUserById;
using Glazion.Application.Features.Admin.Users.Queries.GetUsers;
using Glazion.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Glazion.Api.Controllers.V2.Admin;

[Route("api/v2/admin/users")]
[Authorize(Roles = "Admin")]
public sealed class AdminUsersController(IMediator mediator) : ApiControllerBase
{
    public sealed record CreateUserRequest(string Username, string Password, string DisplayName);
    public sealed record SetStatusRequest(AccountStatus Status);

    [HttpGet]
    public async Task<ActionResult<PagedResult<UserDto>>> List(
        [FromQuery] string? cursor,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(new GetUsersQuery(cursor, pageSize), cancellationToken);
        return Ok(result);
    }

    [HttpGet("{userId:guid}")]
    public async Task<ActionResult<UserDto>> GetById(Guid userId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetUserByIdQuery(userId), cancellationToken);
        return ToActionResult(result);
    }

    [HttpPost]
    public async Task<ActionResult<UserDto>> Create(
        [FromBody] CreateUserRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateUserCommand(request.Username, request.Password, request.DisplayName);
        var result = await mediator.Send(command, cancellationToken);
        if (result.IsFailure) return ToActionResult(result);
        return CreatedAtAction(nameof(GetById), new { userId = result.Value!.Id }, result.Value);
    }

    [HttpPatch("{userId:guid}/status")]
    public async Task<IActionResult> SetStatus(
        Guid userId,
        [FromBody] SetStatusRequest request,
        CancellationToken cancellationToken)
    {
        var command = new SetUserStatusCommand(userId, request.Status, CurrentUserId);
        var result = await mediator.Send(command, cancellationToken);
        return ToResult(result);
    }
}
