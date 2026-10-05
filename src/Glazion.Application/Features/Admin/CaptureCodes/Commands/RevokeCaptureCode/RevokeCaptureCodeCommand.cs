using Glazion.Domain.Common;
using MediatR;

namespace Glazion.Application.Features.Admin.CaptureCodes.Commands.RevokeCaptureCode;

public sealed record RevokeCaptureCodeCommand(Guid CaptureCodeId, Guid ActorId) : IRequest<Result<bool>>;
