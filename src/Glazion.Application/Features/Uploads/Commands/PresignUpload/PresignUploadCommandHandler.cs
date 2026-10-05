using Glazion.Application.Common.Interfaces;
using Glazion.Application.Features.Uploads.DTOs;
using Glazion.Domain.Common;
using Glazion.Domain.Enums;
using Glazion.Domain.Errors;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.Uploads.Commands.PresignUpload;

public sealed class PresignUploadCommandHandler(IGlazionDbContext db, IR2ObjectStorage storage)
    : IRequestHandler<PresignUploadCommand, Result<PresignDto>>
{
    public async Task<Result<PresignDto>> Handle(PresignUploadCommand request, CancellationToken cancellationToken)
    {
        var upload = await db.Uploads.AsNoTracking().SingleOrDefaultAsync(
            u => u.Id == request.UploadId && u.OwnerUserId == request.OwnerUserId,
            cancellationToken);

        if (upload is null) return Result.Failure<PresignDto>(DomainErrors.Upload.NotFound);
        if (upload.Status != UploadStatus.AwaitingUpload)
            return Result.Failure<PresignDto>(DomainErrors.Upload.InvalidStateTransition);

        var signed = await storage.CreatePutUrlAsync(upload.ObjectKey, upload.ContentType, cancellationToken);
        return Result.Success(new PresignDto(
            upload.Id, "PUT", signed.Url, signed.ObjectKey, signed.ExpiresAt, signed.Headers));
    }
}
