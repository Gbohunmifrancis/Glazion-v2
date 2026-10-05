using Glazion.Domain.Common;
using MediatR;

namespace Glazion.Application.Features.Admin.CaptureCodes.Commands.RemoveRecipeFromCode;

public sealed record RemoveRecipeFromCodeCommand(Guid CaptureCodeId, Guid RecipeId, Guid ActorId) : IRequest<Result<bool>>;
