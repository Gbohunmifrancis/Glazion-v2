namespace Glazion.Domain.Entities;

public sealed class Recipe
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public string RecipeJson { get; private set; } = "{}";
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyCollection<CodeRecipe> Codes { get; private set; } = new List<CodeRecipe>();

    private Recipe() { }

    public static Recipe Create(string name, string description, string recipeJson) =>
        new()
        {
            Id = Guid.NewGuid(),
            Name = name.Trim(),
            Description = description.Trim(),
            RecipeJson = recipeJson,
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

    public void Update(string name, string description, string recipeJson)
    {
        Name = name.Trim();
        Description = description.Trim();
        RecipeJson = recipeJson;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Deactivate() { IsActive = false; UpdatedAt = DateTimeOffset.UtcNow; }
}
