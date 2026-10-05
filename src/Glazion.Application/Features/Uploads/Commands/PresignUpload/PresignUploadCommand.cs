using Glazion.Application.Features.Uploads.DTOs;
using Glazion.Domain.Common;
using MediatR;

namespace Glazion.Application.Features.Uploads.Commands.PresignUpload;

public sealed record PresignUploadCommand(Guid UploadId, Guid OwnerUserId) : IRequest<Result<PresignDto>>;
