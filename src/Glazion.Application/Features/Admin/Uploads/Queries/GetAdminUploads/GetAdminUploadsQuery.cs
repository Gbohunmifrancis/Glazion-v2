using Glazion.Application.Common;
using Glazion.Application.Features.Admin.Uploads.DTOs;
using Glazion.Domain.Enums;
using MediatR;

namespace Glazion.Application.Features.Admin.Uploads.Queries.GetAdminUploads;

public sealed record GetAdminUploadsQuery(
    UploadStatus? StatusFilter,
    Guid? OwnerUserIdFilter,
    string? Cursor,
    int PageSize = 50) : IRequest<PagedResult<AdminUploadDto>>;
