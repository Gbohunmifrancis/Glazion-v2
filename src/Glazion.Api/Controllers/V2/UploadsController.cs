using Glazion.Api.Common;
using Glazion.Application.Common;
using Glazion.Application.Features.Uploads.Commands.CancelUpload;
using Glazion.Application.Features.Uploads.Commands.CompleteUpload;
using Glazion.Application.Features.Uploads.Commands.CreateUpload;
using Glazion.Application.Features.Uploads.Commands.PresignUpload;
using Glazion.Application.Features.Uploads.DTOs;
using Glazion.Application.Features.Uploads.Queries.GetMyUploads;
using Glazion.Application.Features.Uploads.Queries.GetUpload;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Glazion.Api.Controllers.V2;

[Route("api/v2/uploads")]
[Authorize]
public sealed class UploadsController(IMediator mediator) : ApiControllerBase
{
    public sealed record CreateUploadRequest(
        Guid CaptureCodeId,
        string FileName,
        string ContentType,
        long SizeBytes,
        string? Sha256,
        Guid? RecipeId);

    public sealed record CompleteUploadRequest(string? Sha256);

    [HttpPost]
    public async Task<ActionResult<UploadDto>> Create(
        [FromBody] CreateUploadRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateUploadCommand(
            CurrentUserId, request.CaptureCodeId,
            request.FileName, request.ContentType,
            request.SizeBytes, request.Sha256, request.RecipeId);
        var result = await mediator.Send(command, cancellationToken);
        if (result.IsFailure) return ToActionResult(result);
        return CreatedAtAction(nameof(Get), new { uploadId = result.Value!.Id }, result.Value);
    }

    [HttpPost("{uploadId:guid}/presign")]
    public async Task<ActionResult<PresignDto>> Presign(
        Guid uploadId,
        CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new PresignUploadCommand(uploadId, CurrentUserId), cancellationToken);
        return ToActionResult(result);
    }

    [HttpPost("{uploadId:guid}/complete")]
    public async Task<ActionResult<UploadDto>> Complete(
        Guid uploadId,
        [FromBody] CompleteUploadRequest request,
        CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new CompleteUploadCommand(uploadId, CurrentUserId, request.Sha256), cancellationToken);
        return ToActionResult(result);
    }

    [HttpGet("{uploadId:guid}")]
    public async Task<ActionResult<UploadDto>> Get(
        Guid uploadId,
        CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetUploadQuery(uploadId, CurrentUserId), cancellationToken);
        return ToActionResult(result);
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<UploadDto>>> List(
        [FromQuery] string? cursor,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(new GetMyUploadsQuery(CurrentUserId, cursor, pageSize), cancellationToken);
        return Ok(result);
    }

    [HttpPost("{uploadId:guid}/cancel")]
    public async Task<IActionResult> Cancel(
        Guid uploadId,
        CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new CancelUploadCommand(uploadId, CurrentUserId), cancellationToken);
        return ToResult(result);
    }
}
