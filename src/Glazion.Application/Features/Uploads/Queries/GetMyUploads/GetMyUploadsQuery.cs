using Glazion.Application.Common;
using Glazion.Application.Features.Uploads.DTOs;
using MediatR;

namespace Glazion.Application.Features.Uploads.Queries.GetMyUploads;

public sealed record GetMyUploadsQuery(
    Guid OwnerUserId,
    string? Cursor,
    int PageSize = 20) : IRequest<PagedResult<UploadDto>>;
