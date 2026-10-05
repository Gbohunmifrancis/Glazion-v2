using Glazion.Application.Common.Interfaces;
using Glazion.Domain.Common;
using Glazion.Domain.Entities;
using Glazion.Domain.Errors;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.Admin.CaptureCodes.Commands.RemoveRecipeFromCode;

public sealed class RemoveRecipeFromCodeCommandHandler(IGlazionDbContext db)
    : IRequestHandler<RemoveRecipeFromCodeCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(RemoveRecipeFromCodeCommand request, CancellationToken cancellationToken)
    {
        var codeExists = await db.CaptureCodes.AnyAsync(c => c.Id == request.CaptureCodeId, cancellationToken);
        if (!codeExists) return Result.Failure<bool>(DomainErrors.CaptureCode.NotFound);

        // Existing uploads keep their RecipeId; only new uploads under this code lose the recipe
        var assignment = await db.CodeRecipes.SingleOrDefaultAsync(
            cr => cr.CaptureCodeId == request.CaptureCodeId && cr.RecipeId == request.RecipeId,
            cancellationToken);
        if (assignment is null) return Result.Failure<bool>(DomainErrors.CaptureCode.RecipeNotAssigned);

        db.CodeRecipes.Remove(assignment);
        db.AuditEvents.Add(AuditEvent.Create(
            "CaptureCode", request.CaptureCodeId, request.ActorId, "RecipeRemoved",
            newValueJson: System.Text.Json.JsonSerializer.Serialize(request.RecipeId)));
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success(true);
    }
}
