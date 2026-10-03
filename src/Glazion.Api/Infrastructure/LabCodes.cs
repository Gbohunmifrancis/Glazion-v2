using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Glazion.Api.Data;
using Glazion.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Api.Infrastructure;

/// <summary>
/// The lab code system: {Group}{Participant}-B{Base}-{Recipe:000}, e.g. A03-B2-009.
/// A03 = group A, participant 03; B2 = that participant's second registered base glaze; 009 = ninth variation under it.
/// The code identifies a record; the database holds the complete formulation.
/// </summary>
public static partial class LabCode
{
    public const int MaxRecipeNumber = 999;

    [GeneratedRegex("^[A-Z][0-9]{2}$")] private static partial Regex ParticipantPattern();
    [GeneratedRegex("^([A-Z][0-9]{2})-B([1-9][0-9]*)$")] private static partial Regex BasePattern();
    [GeneratedRegex("^([A-Z][0-9]{2})-B([1-9][0-9]*)-([0-9]{3})$")] private static partial Regex RecipePattern();

    public static bool IsValidParticipant(string? code) => code is not null && ParticipantPattern().IsMatch(code);
    public static string NormalizeParticipant(string code) => code.Trim().ToUpperInvariant();

    public static string Base(string participant, int baseNumber)
    {
        if (!IsValidParticipant(participant)) throw new ArgumentException("Participant code must be a letter followed by two digits, e.g. A03.", nameof(participant));
        if (baseNumber < 1) throw new ArgumentOutOfRangeException(nameof(baseNumber));
        return $"{participant}-B{baseNumber.ToString(CultureInfo.InvariantCulture)}";
    }

    public static string Recipe(string participant, int baseNumber, int recipeNumber)
    {
        if (recipeNumber is < 1 or > MaxRecipeNumber) throw new ArgumentOutOfRangeException(nameof(recipeNumber), "Recipe numbers run from 001 to 999.");
        return $"{Base(participant, baseNumber)}-{recipeNumber.ToString("000", CultureInfo.InvariantCulture)}";
    }

    public static bool TryParseBase(string? code, out string participant, out int baseNumber)
    {
        participant = string.Empty; baseNumber = 0;
        if (code is null) return false;
        var match = BasePattern().Match(code.Trim().ToUpperInvariant());
        if (!match.Success) return false;
        participant = match.Groups[1].Value;
        baseNumber = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
        return true;
    }

    public static bool TryParseRecipe(string? code, out string participant, out int baseNumber, out int recipeNumber)
    {
        participant = string.Empty; baseNumber = 0; recipeNumber = 0;
        if (code is null) return false;
        var match = RecipePattern().Match(code.Trim().ToUpperInvariant());
        if (!match.Success) return false;
        participant = match.Groups[1].Value;
        baseNumber = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
        recipeNumber = int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
        return recipeNumber >= 1;
    }

    /// <summary>Canonical upper-case form of a recipe code, or null when the input is not a recipe code.</summary>
    public static string? NormalizeRecipe(string? code) => TryParseRecipe(code, out var p, out var b, out var r) ? Recipe(p, b, r) : null;
}

public sealed record MaterialRow(string RawName, decimal Amount, string Unit);

public sealed class LabCodeException(int statusCode, string code, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string Code { get; } = code;
}

/// <summary>
/// Issues codes and enforces the register rules: numbers come from a monotonically increasing sequence per owner
/// (bases) and per base (recipes) and are never reused; formulations are append-only; an attempt to register a
/// number twice is rejected by the unique indexes and retried once with the next number.
/// </summary>
public sealed class LabCodeService(GlazionDbContext db)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly HashSet<string> Units = new(StringComparer.OrdinalIgnoreCase) { "%", "g", "kg", "oz", "lb" };

    public async Task AssignParticipantCodeAsync(AppUser user, string code, CancellationToken cancellationToken)
    {
        var normalized = LabCode.NormalizeParticipant(code);
        if (!LabCode.IsValidParticipant(normalized)) throw new LabCodeException(400, "invalid_participant_code", "Participant code must be a group letter followed by two digits, e.g. A03.");
        if (user.ParticipantCode == normalized) return;
        if (user.ParticipantCode is not null && await db.BaseGlazes.AnyAsync(x => x.OwnerUserId == user.Id, cancellationToken))
            throw new LabCodeException(409, "participant_code_in_use", "This participant already has registered bases; the participant code cannot change because codes written on tiles would stop matching.");
        if (await db.Users.AnyAsync(x => x.ParticipantCode == normalized && x.Id != user.Id, cancellationToken))
            throw new LabCodeException(409, "participant_code_taken", $"Participant code {normalized} is already assigned.");
        user.ParticipantCode = normalized;
        user.UpdatedAt = DateTimeOffset.UtcNow;
    }

    public async Task<BaseGlaze> RegisterBaseAsync(AppUser owner, string name, string? description, IReadOnlyList<MaterialRow> formulation, string? derivedFromBaseCode, string? changeNote, Guid actorId, CancellationToken cancellationToken)
    {
        if (owner.ParticipantCode is null) throw new LabCodeException(409, "participant_code_missing", "Assign a participant code (e.g. A03) before registering base glazes.");
        if (string.IsNullOrWhiteSpace(name) || name.Length > 180) throw new LabCodeException(400, "invalid_name", "Base name is required (max 180 characters).");
        ValidateRows(formulation, "formulation", requireAny: true);

        BaseGlaze? parent = null;
        if (!string.IsNullOrWhiteSpace(derivedFromBaseCode))
        {
            parent = await db.BaseGlazes.SingleOrDefaultAsync(x => x.Code == derivedFromBaseCode.Trim().ToUpperInvariant(), cancellationToken)
                     ?? throw new LabCodeException(404, "base_not_found", $"Base {derivedFromBaseCode} does not exist.");
            if (string.IsNullOrWhiteSpace(changeNote)) throw new LabCodeException(400, "change_note_required", "State what changed relative to the base this one is derived from, e.g. \"Original base + 2% rutile\".");
        }

        for (var attempt = 1; ; attempt++)
        {
            var next = (await db.BaseGlazes.Where(x => x.OwnerUserId == owner.Id).MaxAsync(x => (int?)x.BaseNumber, cancellationToken) ?? 0) + 1;
            var entity = new BaseGlaze
            {
                Id = Guid.CreateVersion7(),
                OwnerUserId = owner.Id,
                ParticipantCode = owner.ParticipantCode,
                BaseNumber = next,
                Code = LabCode.Base(owner.ParticipantCode, next),
                Name = name.Trim(),
                Description = description?.Trim() ?? string.Empty,
                FormulationJson = JsonSerializer.Serialize(Normalize(formulation), Json),
                DerivedFromBaseId = parent?.Id,
                ChangeNote = changeNote?.Trim(),
                CreatedBy = actorId
            };
            db.BaseGlazes.Add(entity);
            try { await db.SaveChangesAsync(cancellationToken); return entity; }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex) && attempt < 3)
            {
                db.Entry(entity).State = EntityState.Detached; // another request took this number; take the next one
            }
        }
    }

    public async Task<Recipe> RegisterVariationAsync(BaseGlaze baseGlaze, string name, string? description, IReadOnlyList<MaterialRow> additions, Guid? ownerUserId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 180) throw new LabCodeException(400, "invalid_name", "Recipe name is required (max 180 characters).");
        ValidateRows(additions, "additions", requireAny: false);

        for (var attempt = 1; ; attempt++)
        {
            var next = (await db.Recipes.Where(x => x.BaseGlazeId == baseGlaze.Id).MaxAsync(x => x.RecipeNumber, cancellationToken) ?? 0) + 1;
            if (next > LabCode.MaxRecipeNumber) throw new LabCodeException(409, "base_full", $"{baseGlaze.Code} already has {LabCode.MaxRecipeNumber} variations. Register a new base.");
            var baseRows = JsonSerializer.Deserialize<List<MaterialRow>>(baseGlaze.FormulationJson, Json) ?? [];
            var additionRows = Normalize(additions);
            var entity = new Recipe
            {
                Id = Guid.CreateVersion7(),
                Name = name.Trim(),
                Description = description?.Trim() ?? string.Empty,
                SourceType = RecipeSourceType.Manual,
                OwnerUserId = ownerUserId,
                BaseGlazeId = baseGlaze.Id,
                RecipeNumber = next,
                Code = LabCode.Recipe(baseGlaze.ParticipantCode, baseGlaze.BaseNumber, next),
                AdditionsJson = JsonSerializer.Serialize(additionRows, Json),
                RecipeJson = JsonSerializer.Serialize(new { baseCode = baseGlaze.Code, baseFormulation = baseRows, additions = additionRows, full = Combine(baseRows, additionRows) }, Json)
            };
            db.Recipes.Add(entity);
            try { await db.SaveChangesAsync(cancellationToken); return entity; }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex) && attempt < 3)
            {
                db.Entry(entity).State = EntityState.Detached;
            }
        }
    }

    public async Task<Recipe?> FindByCodeAsync(string? code, CancellationToken cancellationToken)
    {
        var normalized = LabCode.NormalizeRecipe(code);
        return normalized is null ? null : await db.Recipes.Include(x => x.BaseGlaze).SingleOrDefaultAsync(x => x.Code == normalized, cancellationToken);
    }

    /// <summary>Base rows plus additions; a material present in both is listed once with the summed amount (same unit required).</summary>
    public static IReadOnlyList<MaterialRow> Combine(IReadOnlyList<MaterialRow> baseRows, IReadOnlyList<MaterialRow> additions)
    {
        var result = new List<MaterialRow>(baseRows);
        foreach (var add in additions)
        {
            var i = result.FindIndex(r => string.Equals(r.RawName, add.RawName, StringComparison.OrdinalIgnoreCase) && string.Equals(r.Unit, add.Unit, StringComparison.OrdinalIgnoreCase));
            if (i >= 0) result[i] = result[i] with { Amount = result[i].Amount + add.Amount };
            else result.Add(add);
        }
        return result;
    }

    private static List<MaterialRow> Normalize(IReadOnlyList<MaterialRow> rows) => rows.Select(r => new MaterialRow(r.RawName.Trim(), r.Amount, r.Unit.Trim())).ToList();

    private static void ValidateRows(IReadOnlyList<MaterialRow>? rows, string field, bool requireAny)
    {
        if (rows is null || rows.Count == 0) { if (requireAny) throw new LabCodeException(400, "formulation_required", $"At least one material row is required in {field}."); return; }
        if (rows.Count > 200) throw new LabCodeException(400, "too_many_rows", $"{field} may contain at most 200 rows.");
        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(row.RawName) || row.RawName.Length > 255) throw new LabCodeException(400, "invalid_material_name", $"Every {field} row needs a material name (max 255 characters).");
            if (row.Amount < 0) throw new LabCodeException(400, "invalid_amount", $"Amount for '{row.RawName}' must be zero or positive.");
            if (string.IsNullOrWhiteSpace(row.Unit) || !Units.Contains(row.Unit.Trim())) throw new LabCodeException(400, "invalid_unit", $"Unit for '{row.RawName}' must be one of %, g, kg, oz, lb.");
        }
    }

    private static bool IsUniqueViolation(DbUpdateException ex) => ex.InnerException is Npgsql.PostgresException { SqlState: "23505" };
}
