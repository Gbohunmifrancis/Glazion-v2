using Glazion.Application.Features.Uploads.DTOs;
using Glazion.Domain.Common;
using MediatR;

namespace Glazion.Application.Features.Uploads.Queries.GetUpload;

public sealed record GetUploadQuery(Guid UploadId, Guid OwnerUserId) : IRequest<Result<UploadDto>>;
