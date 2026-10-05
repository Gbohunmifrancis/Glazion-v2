using Glazion.Application.Common.Interfaces;
using Glazion.Application.Features.Admin.Recipes.DTOs;
using Glazion.Application.Features.CaptureContext.DTOs;
using Glazion.Domain.Common;
using Glazion.Domain.Errors;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.CaptureContext.Queries;

public sealed class GetCaptureContextQueryHandler(IGlazionDbContext db)
    : IRequestHandler<GetCaptureContextQuery, Result<CaptureContextDto>>
{
    public async Task<Result<CaptureContextDto>> Handle(GetCaptureContextQuery request, CancellationToken cancellationToken)
    {
        var code = await db.CaptureCodes.AsNoTracking()
            .Where(c => c.AssignedUserId == request.UserId
                        && c.IsActive
                        && (c.ExpiresAt == null || c.ExpiresAt > DateTimeOffset.UtcNow))
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (code is null)
            return Result.Failure<CaptureContextDto>(DomainErrors.CaptureCode.NoActiveCode);

        var recipes = await db.CodeRecipes.AsNoTracking()
            .Where(cr => cr.CaptureCodeId == code.Id && cr.Recipe.IsActive)
            .OrderBy(cr => cr.Recipe.Name)
            .Select(cr => new RecipeDto(
                cr.Recipe.Id, cr.Recipe.Name, cr.Recipe.Description,
                cr.Recipe.RecipeJson, cr.Recipe.IsActive,
                cr.Recipe.CreatedAt, cr.Recipe.UpdatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new CaptureContextDto(
            code.Id, code.MaskedSuffix, code.LabelPrefix, code.ExpiresAt, recipes));
    }
}
