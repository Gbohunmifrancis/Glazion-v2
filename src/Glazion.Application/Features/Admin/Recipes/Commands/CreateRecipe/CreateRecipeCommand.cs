using Glazion.Application.Features.Admin.Recipes.DTOs;
using Glazion.Domain.Common;
using MediatR;

namespace Glazion.Application.Features.Admin.Recipes.Commands.CreateRecipe;

public sealed record CreateRecipeCommand(
    string Name,
    string? Description,
    string RecipeJson,
    Guid ActorId) : IRequest<Result<RecipeDto>>;
