using Glazion.Domain.Common;
using MediatR;

namespace Glazion.Application.Features.Admin.CaptureCodes.Commands.AssignRecipesToCode;

public sealed record AssignRecipesToCodeCommand(
    Guid CaptureCodeId,
    IReadOnlyCollection<Guid> RecipeIds,
    Guid ActorId) : IRequest<Result<bool>>;
