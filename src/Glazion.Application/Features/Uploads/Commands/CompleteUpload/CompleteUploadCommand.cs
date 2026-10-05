using Glazion.Application.Features.Uploads.DTOs;
using Glazion.Domain.Common;
using MediatR;

namespace Glazion.Application.Features.Uploads.Commands.CompleteUpload;

public sealed record CompleteUploadCommand(
    Guid UploadId,
    Guid OwnerUserId,
    string? Sha256) : IRequest<Result<UploadDto>>;
