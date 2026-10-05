using Glazion.Application.Features.Admin.CaptureCodes.DTOs;
using Glazion.Domain.Common;
using MediatR;

namespace Glazion.Application.Features.Admin.CaptureCodes.Commands.CreateCaptureCode;

public sealed record CreateCaptureCodeCommand(
    Guid AssignedUserId,
    string? LabelPrefix,
    Guid? InstructionVersionId,
    Guid? DefaultTileVariantId,
    DateTimeOffset? ExpiresAt,
    Guid ActorId) : IRequest<Result<CaptureCodeDto>>;
