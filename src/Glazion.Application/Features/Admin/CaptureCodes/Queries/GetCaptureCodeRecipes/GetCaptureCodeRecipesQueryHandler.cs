using Glazion.Application.Common.Interfaces;
using Glazion.Application.Features.Admin.Recipes.DTOs;
using Glazion.Domain.Common;
using Glazion.Domain.Errors;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.Admin.CaptureCodes.Queries.GetCaptureCodeRecipes;

public sealed class GetCaptureCodeRecipesQueryHandler(IGlazionDbContext db)
    : IRequestHandler<GetCaptureCodeRecipesQuery, Result<IReadOnlyList<RecipeDto>>>
{
    public async Task<Result<IReadOnlyList<RecipeDto>>> Handle(GetCaptureCodeRecipesQuery request, CancellationToken cancellationToken)
    {
        var codeExists = await db.CaptureCodes.AnyAsync(c => c.Id == request.CaptureCodeId, cancellationToken);
        if (!codeExists) return Result.Failure<IReadOnlyList<RecipeDto>>(DomainErrors.CaptureCode.NotFound);

        // Admin view: includes inactive recipes (IsActive=false) so they can still be removed
        IReadOnlyList<RecipeDto> recipes = await db.CodeRecipes.AsNoTracking()
            .Where(cr => cr.CaptureCodeId == request.CaptureCodeId)
            .OrderBy(cr => cr.Recipe.Name)
            .Select(cr => new RecipeDto(
                cr.Recipe.Id, cr.Recipe.Name, cr.Recipe.Description,
                cr.Recipe.RecipeJson, cr.Recipe.IsActive,
                cr.Recipe.CreatedAt, cr.Recipe.UpdatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(recipes);
    }
}
