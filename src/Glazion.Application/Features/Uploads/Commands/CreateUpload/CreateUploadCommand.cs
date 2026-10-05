using Glazion.Application.Features.Uploads.DTOs;
using Glazion.Domain.Common;
using MediatR;

namespace Glazion.Application.Features.Uploads.Commands.CreateUpload;

public sealed record CreateUploadCommand(
    Guid OwnerUserId,
    Guid CaptureCodeId,
    string FileName,
    string ContentType,
    long SizeBytes,
    string? Sha256,
    Guid? RecipeId = null) : IRequest<Result<UploadDto>>;
