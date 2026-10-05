using Glazion.Application.Features.Admin.Recipes.DTOs;
using Glazion.Domain.Common;
using MediatR;

namespace Glazion.Application.Features.Admin.CaptureCodes.Queries.GetCaptureCodeRecipes;

public sealed record GetCaptureCodeRecipesQuery(Guid CaptureCodeId) : IRequest<Result<IReadOnlyList<RecipeDto>>>;
