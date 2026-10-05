using Glazion.Application.Common.Interfaces;
using Glazion.Domain.Common;
using Glazion.Domain.Enums;
using Glazion.Domain.Errors;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.Uploads.Commands.CancelUpload;

public sealed class CancelUploadCommandHandler(IGlazionDbContext db)
    : IRequestHandler<CancelUploadCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(CancelUploadCommand request, CancellationToken cancellationToken)
    {
        var upload = await db.Uploads.SingleOrDefaultAsync(
            u => u.Id == request.UploadId && u.OwnerUserId == request.OwnerUserId,
            cancellationToken);

        if (upload is null) return Result.Failure<bool>(DomainErrors.Upload.NotFound);
        if (upload.Status is UploadStatus.Approved or UploadStatus.Cancelled)
            return Result.Success(true); // Already in terminal state — idempotent
        if (upload.Status is not (UploadStatus.Created or UploadStatus.AwaitingUpload or UploadStatus.Failed))
            return Result.Failure<bool>(DomainErrors.Upload.InvalidStateTransition);

        upload.Cancel();
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success(true);
    }
}
