namespace Glazion.Domain.Entities;

public sealed class CodeRecipe
{
    public Guid CaptureCodeId { get; private set; }
    public CaptureCode CaptureCode { get; private set; } = null!;
    public Guid RecipeId { get; private set; }
    public Recipe Recipe { get; private set; } = null!;
    public DateTimeOffset AssignedAt { get; private set; }

    private CodeRecipe() { }

    public static CodeRecipe Create(Guid captureCodeId, Guid recipeId) =>
        new() { CaptureCodeId = captureCodeId, RecipeId = recipeId, AssignedAt = DateTimeOffset.UtcNow };
}
