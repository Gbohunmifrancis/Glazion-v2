using Glazion.Application.Common.Interfaces;
using Glazion.Application.Features.Uploads.Commands.CreateUpload;
using Glazion.Application.Features.Uploads.DTOs;
using Glazion.Domain.Common;
using Glazion.Domain.Enums;
using Glazion.Domain.Errors;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.Uploads.Queries.GetUpload;

public sealed class GetUploadQueryHandler(IGlazionDbContext db, IR2ObjectStorage storage)
    : IRequestHandler<GetUploadQuery, Result<UploadDto>>
{
    public async Task<Result<UploadDto>> Handle(GetUploadQuery request, CancellationToken cancellationToken)
    {
        var upload = await db.Uploads.AsNoTracking().Include(u => u.Recipe).SingleOrDefaultAsync(
            u => u.Id == request.UploadId && u.OwnerUserId == request.OwnerUserId,
            cancellationToken);

        if (upload is null) return Result.Failure<UploadDto>(DomainErrors.Upload.NotFound);

        Uri? url = null;
        if (upload.Status is UploadStatus.Uploaded or UploadStatus.Validating
            or UploadStatus.NeedsReview or UploadStatus.Approved or UploadStatus.Indexing or UploadStatus.Indexed)
            url = await storage.CreateGetUrlAsync(upload.ObjectKey, cancellationToken);

        return Result.Success(CreateUploadCommandHandler.ToDto(upload, url));
    }
}
