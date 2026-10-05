using Glazion.Application.Common;
using Glazion.Application.Features.Admin.CaptureCodes.DTOs;
using MediatR;

namespace Glazion.Application.Features.Admin.CaptureCodes.Queries.GetCaptureCodes;

public sealed record GetCaptureCodesQuery(
    Guid? AssignedUserId,
    bool? ActiveOnly,
    string? Cursor,
    int PageSize = 50) : IRequest<PagedResult<CaptureCodeDto>>;
