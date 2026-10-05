using Glazion.Application.Common.Interfaces;
using Glazion.Application.Features.Uploads.Commands.CreateUpload;
using Glazion.Application.Features.Uploads.DTOs;
using Glazion.Domain.Common;
using Glazion.Domain.Enums;
using Glazion.Domain.Errors;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.Uploads.Commands.CompleteUpload;

public sealed class CompleteUploadCommandHandler(IGlazionDbContext db, IR2ObjectStorage storage)
    : IRequestHandler<CompleteUploadCommand, Result<UploadDto>>
{
    public async Task<Result<UploadDto>> Handle(CompleteUploadCommand request, CancellationToken cancellationToken)
    {
        var upload = await db.Uploads.Include(u => u.Recipe).SingleOrDefaultAsync(
            u => u.Id == request.UploadId && u.OwnerUserId == request.OwnerUserId,
            cancellationToken);

        if (upload is null) return Result.Failure<UploadDto>(DomainErrors.Upload.NotFound);

        // Idempotency: already completed states
        if (upload.Status is UploadStatus.Uploaded or UploadStatus.Validating
            or UploadStatus.NeedsReview or UploadStatus.Approved)
        {
            var existingUrl = await storage.CreateGetUrlAsync(upload.ObjectKey, cancellationToken);
            return Result.Success(CreateUploadCommandHandler.ToDto(upload, existingUrl));
        }

        if (upload.Status != UploadStatus.AwaitingUpload)
            return Result.Failure<UploadDto>(DomainErrors.Upload.InvalidStateTransition);

        // Verify object exists in R2
        var stored = await storage.HeadAsync(upload.ObjectKey, cancellationToken);
        if (stored is null) return Result.Failure<UploadDto>(DomainErrors.Upload.ObjectNotFound);
        if (stored.Size != upload.DeclaredSizeBytes) return Result.Failure<UploadDto>(DomainErrors.Upload.SizeMismatch);
        if (!string.IsNullOrWhiteSpace(stored.ContentType)
            && !string.Equals(stored.ContentType, upload.ContentType, StringComparison.OrdinalIgnoreCase))
            return Result.Failure<UploadDto>(DomainErrors.Upload.ContentTypeMismatch);
        if (!string.IsNullOrWhiteSpace(upload.DeclaredSha256)
            && !string.IsNullOrWhiteSpace(request.Sha256)
            && !string.Equals(upload.DeclaredSha256, request.Sha256, StringComparison.OrdinalIgnoreCase))
            return Result.Failure<UploadDto>(DomainErrors.Upload.ChecksumMismatch);

        upload.MarkUploaded(stored.Size, stored.ETag);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another request completed this upload concurrently; reload and return current state
            db.Uploads.Entry(upload).State = EntityState.Detached;
            var current = await db.Uploads.AsNoTracking().Include(u => u.Recipe).SingleAsync(u => u.Id == request.UploadId, cancellationToken);
            var existingUrl = await storage.CreateGetUrlAsync(current.ObjectKey, cancellationToken);
            return Result.Success(CreateUploadCommandHandler.ToDto(current, existingUrl));
        }

        var downloadUrl = await storage.CreateGetUrlAsync(upload.ObjectKey, cancellationToken);
        return Result.Success(CreateUploadCommandHandler.ToDto(upload, downloadUrl));
    }
}
