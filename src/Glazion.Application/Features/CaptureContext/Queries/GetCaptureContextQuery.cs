using Glazion.Application.Features.CaptureContext.DTOs;
using Glazion.Domain.Common;
using MediatR;

namespace Glazion.Application.Features.CaptureContext.Queries;

public sealed record GetCaptureContextQuery(Guid UserId) : IRequest<Result<CaptureContextDto>>;
