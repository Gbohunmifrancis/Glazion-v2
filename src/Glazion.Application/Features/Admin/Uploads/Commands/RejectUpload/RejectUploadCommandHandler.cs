using Glazion.Application.Common.Interfaces;
using Glazion.Domain.Common;
using Glazion.Domain.Entities;
using Glazion.Domain.Enums;
using Glazion.Domain.Errors;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.Admin.Uploads.Commands.RejectUpload;

public sealed class RejectUploadCommandHandler(IGlazionDbContext db)
    : IRequestHandler<RejectUploadCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(RejectUploadCommand request, CancellationToken cancellationToken)
    {
        var upload = await db.Uploads.SingleOrDefaultAsync(u => u.Id == request.UploadId, cancellationToken);
        if (upload is null) return Result.Failure<bool>(DomainErrors.Upload.NotFound);
        if (upload.Status is UploadStatus.Approved or UploadStatus.Cancelled)
            return Result.Failure<bool>(DomainErrors.Upload.InvalidStateTransition);

        upload.Reject(request.ReviewerUserId, request.Reason);
        db.AuditEvents.Add(AuditEvent.Create("Upload", upload.Id, request.ReviewerUserId, "Rejected",
            newValueJson: $"{{\"reason\":\"{request.Reason}\"}}")
        );

        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { return Result.Failure<bool>(DomainErrors.Upload.InvalidStateTransition); }

        return Result.Success(true);
    }
}
