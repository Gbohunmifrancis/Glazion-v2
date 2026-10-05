namespace Glazion.Application.Features.Admin.Recipes.DTOs;

public sealed record RecipeDto(
    Guid Id,
    string Name,
    string Description,
    string RecipeJson,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
