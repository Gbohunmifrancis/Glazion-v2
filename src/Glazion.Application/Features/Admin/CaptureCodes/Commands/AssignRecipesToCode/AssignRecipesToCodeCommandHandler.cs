using Glazion.Application.Common.Interfaces;
using Glazion.Domain.Common;
using Glazion.Domain.Entities;
using Glazion.Domain.Errors;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.Admin.CaptureCodes.Commands.AssignRecipesToCode;

public sealed class AssignRecipesToCodeCommandHandler(IGlazionDbContext db)
    : IRequestHandler<AssignRecipesToCodeCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(AssignRecipesToCodeCommand request, CancellationToken cancellationToken)
    {
        var code = await db.CaptureCodes.SingleOrDefaultAsync(c => c.Id == request.CaptureCodeId && c.IsActive, cancellationToken);
        if (code is null) return Result.Failure<bool>(DomainErrors.CaptureCode.NotFound);

        var recipeIds = request.RecipeIds.Distinct().ToArray();
        var validIds = await db.Recipes
            .Where(r => recipeIds.Contains(r.Id) && r.IsActive)
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);

        if (validIds.Count != recipeIds.Length)
            return Result.Failure<bool>(DomainErrors.Recipe.Inactive);

        // Additive: keep existing assignments and only add recipes the code does not already have
        var existingIds = await db.CodeRecipes
            .Where(cr => cr.CaptureCodeId == request.CaptureCodeId && recipeIds.Contains(cr.RecipeId))
            .Select(cr => cr.RecipeId)
            .ToListAsync(cancellationToken);
        var addedIds = recipeIds.Except(existingIds).ToArray();
        if (addedIds.Length == 0) return Result.Success(true);

        db.CodeRecipes.AddRange(addedIds.Select(id => CodeRecipe.Create(request.CaptureCodeId, id)));

        db.AuditEvents.Add(AuditEvent.Create(
            "CaptureCode", request.CaptureCodeId, request.ActorId, "RecipesAssigned",
            newValueJson: System.Text.Json.JsonSerializer.Serialize(addedIds)));

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success(true);
    }
}
