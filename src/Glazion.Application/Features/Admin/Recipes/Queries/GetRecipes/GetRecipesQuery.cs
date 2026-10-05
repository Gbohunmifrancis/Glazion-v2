using Glazion.Application.Common;
using Glazion.Application.Features.Admin.Recipes.DTOs;
using MediatR;

namespace Glazion.Application.Features.Admin.Recipes.Queries.GetRecipes;

public sealed record GetRecipesQuery(string? Cursor, int PageSize = 50) : IRequest<PagedResult<RecipeDto>>;
