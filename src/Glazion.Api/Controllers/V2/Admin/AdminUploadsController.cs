using Glazion.Api.Common;
using Glazion.Application.Common;
using Glazion.Application.Features.Admin.Uploads.Commands.ApproveUpload;
using Glazion.Application.Features.Admin.Uploads.Commands.RejectUpload;
using Glazion.Application.Features.Admin.Uploads.DTOs;
using Glazion.Application.Features.Admin.Uploads.Queries.GetAdminUploads;
using Glazion.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Glazion.Api.Controllers.V2.Admin;

[Route("api/v2/admin/uploads")]
[Authorize(Roles = "Admin")]
public sealed class AdminUploadsController(IMediator mediator) : ApiControllerBase
{
    public sealed record ApproveRequest(string? Note);
    public sealed record RejectRequest(string Reason);

    [HttpGet]
    public async Task<ActionResult<PagedResult<AdminUploadDto>>> List(
        [FromQuery] UploadStatus? status,
        [FromQuery] Guid? ownerUserId,
        [FromQuery] string? cursor,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(
            new GetAdminUploadsQuery(status, ownerUserId, cursor, pageSize),
            cancellationToken);
        return Ok(result);
    }

    [HttpPost("{uploadId:guid}/approve")]
    public async Task<IActionResult> Approve(
        Guid uploadId,
        [FromBody] ApproveRequest? request,
        CancellationToken cancellationToken)
    {
        var command = new ApproveUploadCommand(uploadId, CurrentUserId, request?.Note);
        var result = await mediator.Send(command, cancellationToken);
        return ToResult(result);
    }

    [HttpPost("{uploadId:guid}/reject")]
    public async Task<IActionResult> Reject(
        Guid uploadId,
        [FromBody] RejectRequest request,
        CancellationToken cancellationToken)
    {
        var command = new RejectUploadCommand(uploadId, CurrentUserId, request.Reason);
        var result = await mediator.Send(command, cancellationToken);
        return ToResult(result);
    }
}
