using Glazion.Application.Common;
using Glazion.Application.Common.Interfaces;
using Glazion.Application.Features.Admin.Recipes.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.Admin.Recipes.Queries.GetRecipes;

public sealed class GetRecipesQueryHandler(IGlazionDbContext db)
    : IRequestHandler<GetRecipesQuery, PagedResult<RecipeDto>>
{
    public async Task<PagedResult<RecipeDto>> Handle(GetRecipesQuery request, CancellationToken cancellationToken)
    {
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var query = db.Recipes.AsNoTracking().Where(r => r.IsActive);
        var total = await query.CountAsync(cancellationToken);
        
        if (!string.IsNullOrWhiteSpace(request.Cursor))
            query = query.Where(r => r.Name.CompareTo(request.Cursor) > 0);
            
        query = query.OrderBy(r => r.Name);

        var items = await query.Take(pageSize + 1).ToListAsync(cancellationToken);
        string? nextCursor = null;
        if (items.Count > pageSize) { nextCursor = items[pageSize - 1].Name; items = items.Take(pageSize).ToList(); }

        return new PagedResult<RecipeDto>(
            items.Select(r => new RecipeDto(r.Id, r.Name, r.Description, r.RecipeJson, r.IsActive, r.CreatedAt, r.UpdatedAt)).ToList(),
            total, nextCursor);
    }
}
