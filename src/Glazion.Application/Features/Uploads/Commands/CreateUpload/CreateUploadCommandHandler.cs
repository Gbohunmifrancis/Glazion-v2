using Glazion.Application.Common.Interfaces;
using Glazion.Application.Features.Uploads.DTOs;
using Glazion.Domain.Common;
using Glazion.Domain.Entities;
using Glazion.Domain.Errors;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.Uploads.Commands.CreateUpload;

public sealed class CreateUploadCommandHandler(IGlazionDbContext db)
    : IRequestHandler<CreateUploadCommand, Result<UploadDto>>
{
    public async Task<Result<UploadDto>> Handle(CreateUploadCommand request, CancellationToken cancellationToken)
    {
        // Verify the capture code is assigned to this user and is still active
        var code = await db.CaptureCodes.AsNoTracking().SingleOrDefaultAsync(
            c => c.Id == request.CaptureCodeId
                 && c.AssignedUserId == request.OwnerUserId
                 && c.IsActive
                 && (c.ExpiresAt == null || c.ExpiresAt > DateTimeOffset.UtcNow),
            cancellationToken);

        if (code is null)
            return Result.Failure<UploadDto>(DomainErrors.CaptureCode.NotFound);

        // A code can carry several recipes; when one is named it must be active and assigned to this code
        string? recipeName = null;
        if (request.RecipeId is { } recipeId)
        {
            recipeName = await db.CodeRecipes.AsNoTracking()
                .Where(cr => cr.CaptureCodeId == code.Id && cr.RecipeId == recipeId && cr.Recipe.IsActive)
                .Select(cr => cr.Recipe.Name)
                .SingleOrDefaultAsync(cancellationToken);

            if (recipeName is null)
                return Result.Failure<UploadDto>(DomainErrors.Recipe.NotOnCaptureCode);
        }

        var uploadId = Guid.NewGuid();
        var extension = Path.GetExtension(request.FileName).ToLowerInvariant();
        var objectKey = $"prod/originals/uploads/{request.OwnerUserId:N}/{uploadId:N}/source{extension}";
        var idempotencyKey = $"{request.OwnerUserId:N}:{uploadId:N}";

        var upload = Upload.Create(
            request.OwnerUserId,
            request.CaptureCodeId,
            objectKey,
            Path.GetFileName(request.FileName),
            request.ContentType,
            request.SizeBytes,
            request.Sha256,
            idempotencyKey,
            request.RecipeId);

        db.Uploads.Add(upload);
        await db.SaveChangesAsync(cancellationToken);

        return Result.Success(ToDto(upload, null, recipeName));
    }

    /// <remarks>Load <see cref="Upload.Recipe"/> (Include) or pass <paramref name="recipeName"/> to populate RecipeName.</remarks>
    internal static UploadDto ToDto(Upload u, Uri? downloadUrl, string? recipeName = null) =>
        new(u.Id, u.Status, u.ObjectKey, u.OriginalFileName, u.ContentType,
            u.DeclaredSizeBytes, u.ActualSizeBytes, u.FailureReason, u.ReviewNote,
            u.CreatedAt, u.UploadedAt, u.CompletedAt, u.ReviewedAt, downloadUrl,
            u.RecipeId, recipeName ?? u.Recipe?.Name);
}
