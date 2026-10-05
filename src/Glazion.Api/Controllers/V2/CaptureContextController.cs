using Glazion.Api.Common;
using Glazion.Application.Features.CaptureContext.DTOs;
using Glazion.Application.Features.CaptureContext.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Glazion.Api.Controllers.V2;

[Route("api/v2/me")]
[Authorize]
public sealed class CaptureContextController(IMediator mediator) : ApiControllerBase
{
    [HttpGet("capture-context")]
    public async Task<ActionResult<CaptureContextDto>> CaptureContext(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetCaptureContextQuery(CurrentUserId), cancellationToken);
        return ToActionResult(result);
    }
}
