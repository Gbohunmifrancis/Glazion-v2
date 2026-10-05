using Glazion.Application.Common.Interfaces;
using Glazion.Application.Features.Admin.Recipes.DTOs;
using Glazion.Domain.Common;
using Glazion.Domain.Entities;
using MediatR;

namespace Glazion.Application.Features.Admin.Recipes.Commands.CreateRecipe;

public sealed class CreateRecipeCommandHandler(IGlazionDbContext db)
    : IRequestHandler<CreateRecipeCommand, Result<RecipeDto>>
{
    public async Task<Result<RecipeDto>> Handle(CreateRecipeCommand request, CancellationToken cancellationToken)
    {
        var recipe = Recipe.Create(request.Name, request.Description ?? string.Empty, request.RecipeJson);
        db.Recipes.Add(recipe);
        db.AuditEvents.Add(AuditEvent.Create("Recipe", recipe.Id, request.ActorId, "Created"));
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success(ToDto(recipe));
    }

    private static RecipeDto ToDto(Recipe r) =>
        new(r.Id, r.Name, r.Description, r.RecipeJson, r.IsActive, r.CreatedAt, r.UpdatedAt);
}
