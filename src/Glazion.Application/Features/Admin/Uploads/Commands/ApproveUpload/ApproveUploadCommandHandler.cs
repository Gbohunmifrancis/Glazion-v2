using Glazion.Application.Common.Interfaces;
using Glazion.Domain.Common;
using Glazion.Domain.Entities;
using Glazion.Domain.Enums;
using Glazion.Domain.Errors;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.Admin.Uploads.Commands.ApproveUpload;

public sealed class ApproveUploadCommandHandler(IGlazionDbContext db)
    : IRequestHandler<ApproveUploadCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(ApproveUploadCommand request, CancellationToken cancellationToken)
    {
        var upload = await db.Uploads.SingleOrDefaultAsync(u => u.Id == request.UploadId, cancellationToken);
        if (upload is null) return Result.Failure<bool>(DomainErrors.Upload.NotFound);
        if (upload.Status is not (UploadStatus.Uploaded or UploadStatus.NeedsReview))
            return Result.Failure<bool>(DomainErrors.Upload.InvalidStateTransition);

        upload.Approve(request.ReviewerUserId, request.Note);
        db.AuditEvents.Add(AuditEvent.Create("Upload", upload.Id, request.ReviewerUserId, "Approved"));

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure<bool>(DomainErrors.Upload.InvalidStateTransition);
        }

        return Result.Success(true);
    }
}
