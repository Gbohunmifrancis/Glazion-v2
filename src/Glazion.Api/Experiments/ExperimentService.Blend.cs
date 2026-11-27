using System.Globalization;
using System.Text.Json;
using Glazion.Api.Contracts;
using Glazion.Api.Domain;
using Glazion.Api.Infrastructure;
using Glazion.Api.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Api.Experiments;

/// <summary>
/// Triaxial and quadriaxial blends (the client's prototype and meeting, 2026-11-26/27): a separate experiment type next
/// to the line blend. The admin picks three or four colorants, the total % and the size; every cup gets its recipe code
/// at once, and the participant mixes each cup fresh (dry base, water, the colorants' grams), dips one tile per clay body
/// and says so. A cup whose mix the base already has (the same materials at the same %) takes that recipe: one mix, one
/// code, whoever tests it.
/// </summary>
public sealed partial class ExperimentService
{
    /// <summary>A blend's settings and cups, stored as the experiment's BlendJson.</summary>
    private sealed class BlendState
    {
        public string Kind { get; set; } = BlendMath.Triaxial;
        public List<string> Materials { get; set; } = [];
        public double TotalPercent { get; set; }
        public int Size { get; set; }
        public List<BlendCup> Cups { get; set; } = [];
    }

    private sealed class BlendCup
    {
        public int Number { get; set; }
        public int Row { get; set; }
        public int Column { get; set; }
        /// <summary>Each material's %, in corner order (0 where it isn't in the cup).</summary>
        public List<double> Percents { get; set; } = [];
        public Guid? RecipeId { get; set; }
        public string? RecipeCode { get; set; }
        public string? RecipeName { get; set; }
        /// <summary>The base already had this mix: the recipe isn't this experiment's own, so replacing the blend leaves it.</summary>
        public bool Reused { get; set; }
        public DateTimeOffset? MixedAt { get; set; }
        public Guid? MixedBy { get; set; }
        public List<Guid> TaskIds { get; set; } = [];
    }

    private static bool IsBlend(Experiment e) => e.Kind is BlendMath.Triaxial or BlendMath.Quadriaxial;

    private static BlendState BlendOf(Experiment e) => JsonSerializer.Deserialize<BlendState>(e.BlendJson ?? "{}", Json) ?? new BlendState();

    private static void RequireLine(Experiment e)
    {
        if (IsBlend(e)) throw ApiProblems.Conflict("blend_experiment", $"This is a {e.Kind} blend: each cup is mixed and dipped on its own, not in steps.");
    }

    private static void RequireBlend(Experiment e)
    {
        if (!IsBlend(e)) throw ApiProblems.Conflict("line_experiment", "This experiment adds its colorants stage by stage: start, dip and refill its steps instead.");
    }

    /// <summary>Checks the blend settings and returns them with their cups (no recipes yet).</summary>
    private static BlendState NewBlend(BlendInput input)
    {
        var kind = input.Kind?.Trim().ToLowerInvariant();
        if (kind is not (BlendMath.Triaxial or BlendMath.Quadriaxial)) throw ApiProblems.Validation("blend.kind", "Choose triaxial or quadriaxial.");
        var count = BlendMath.MaterialCount(kind);
        var materials = (input.Materials ?? []).Select(m => m?.Trim() ?? string.Empty).ToList();
        if (materials.Count != count || materials.Any(string.IsNullOrEmpty))
            throw ApiProblems.Validation("blend.materials", kind == BlendMath.Triaxial ? "Choose three materials: top, bottom left and bottom right." : "Choose four materials, one for each corner.");
        if (materials.Any(m => m.Length > 255)) throw ApiProblems.Validation("blend.materials", "Keep each material name to 255 characters.");
        if (materials.Distinct(StringComparer.OrdinalIgnoreCase).Count() != count) throw ApiProblems.Validation("blend.materials", "Choose a different material for each corner.");
        if (input.TotalPercent is not { } total || !(total > 0) || total > 100)
            throw ApiProblems.Validation("blend.totalPercent", "Give the total of the materials in each cup, above 0 and at most 100% of the dry base.");
        var (min, max) = kind == BlendMath.Triaxial ? (BlendMath.MinRows, BlendMath.MaxRows) : (BlendMath.MinSide, BlendMath.MaxSide);
        if (input.Size is not { } size || size < min || size > max)
            throw ApiProblems.Validation("blend.size", kind == BlendMath.Triaxial ? $"Use {min} to {max} rows." : $"Use a square of {min} by {min} up to {max} by {max}.");
        total = ExperimentMath.Round(total);
        return new BlendState
        {
            Kind = kind, Materials = materials, TotalPercent = total, Size = size,
            Cups = BlendMath.Points(kind, size).Select(p => new BlendCup { Number = p.Number, Row = p.Row, Column = p.Column, Percents = [.. BlendMath.Percents(p, total)] }).ToList()
        };
    }

    /// <summary>The cup's colorants as recipe rows: the materials it holds, in corner order.</summary>
    private static List<MaterialRow> Rows(BlendState blend, BlendCup cup) =>
        blend.Materials.Select((m, i) => (m, p: cup.Percents[i])).Where(x => x.p > 0).Select(x => new MaterialRow(x.m, (decimal)x.p, "%")).ToList();

    /// <summary>What a mix is, whatever order its rows are in: each material (case aside) with its % to 4 decimals.</summary>
    private static string Signature(IEnumerable<MaterialRow> rows) =>
        string.Join("|", rows.Where(r => r.Amount > 0 && r.Unit.Trim() == "%")
            .Select(r => $"{r.RawName.Trim().ToLowerInvariant()}:{Math.Round(r.Amount, 4, MidpointRounding.AwayFromZero).ToString("0.####", CultureInfo.InvariantCulture)}")
            .OrderBy(x => x, StringComparer.Ordinal));

    /// <summary>
    /// Gives every cup its recipe: the base's own recipe with the same mix if there is one, otherwise a new one, numbered
    /// in cup order (row by row from the top).
    /// </summary>
    private async Task AssignRecipesAsync(Experiment experiment, BaseGlaze baseGlaze, BlendState blend, CancellationToken cancellationToken)
    {
        var existing = await db.Recipes.AsNoTracking().Where(r => r.BaseGlazeId == baseGlaze.Id && r.DeletedAt == null)
            .OrderBy(r => r.RecipeNumber).Select(r => new { r.Id, r.Code, r.Name, r.AdditionsJson }).ToListAsync(cancellationToken);
        var bySignature = new Dictionary<string, (Guid Id, string? Code, string Name)>();
        foreach (var r in existing)
            bySignature.TryAdd(Signature(JsonSerializer.Deserialize<List<MaterialRow>>(r.AdditionsJson, Json) ?? []), (r.Id, r.Code, r.Name));

        var fresh = new List<(BlendCup Cup, VariationInput Input)>();
        var shape = blend.Kind == BlendMath.Triaxial ? "triaxial" : "quadriaxial";
        foreach (var cup in blend.Cups)
        {
            var rows = Rows(blend, cup);
            if (bySignature.TryGetValue(Signature(rows), out var found))
            {
                (cup.RecipeId, cup.RecipeCode, cup.RecipeName, cup.Reused) = (found.Id, found.Code, found.Name, true);
                continue;
            }
            var name = $"B{baseGlaze.BaseNumber} + {string.Join(" + ", rows.Select(r => $"{Percent((double)r.Amount)}% {r.RawName}"))}";
            fresh.Add((cup, new VariationInput(name, $"{experiment.Name}: {shape} cup {cup.Number} (row {cup.Row}, cup {cup.Column}).", rows)));
        }
        // At most 100 per call; the calls run in order, so the codes still follow the cups.
        foreach (var chunk in fresh.Chunk(LabCodeService.MaxVariationsPerRequest))
        {
            var recipes = await labCodes.RegisterVariationsAsync(baseGlaze, chunk.Select(c => c.Input).ToList(), experiment.ParticipantUserId, cancellationToken);
            foreach (var ((cup, _), recipe) in chunk.Zip(recipes)) (cup.RecipeId, cup.RecipeCode, cup.RecipeName, cup.Reused) = (recipe.Id, recipe.Code, recipe.Name, false);
        }
    }

    private async Task<ExperimentDto> CreateBlendAsync(CreateExperimentRequest request, BlendInput input, Guid adminId, CancellationToken cancellationToken)
    {
        if (request.Stages is { Count: > 0 }) throw ApiProblems.Validation("stages", "A blend has no colorant stages: send either stages or a blend.");
        var baseGlaze = await BaseAsync(request.BaseCode, cancellationToken);
        var participant = await ParticipantAsync(request.ParticipantUserId, cancellationToken);
        var (dry, water) = (request.DryGrams ?? 100, request.WaterGrams ?? 60);
        if (dry <= 0 || dry > 100_000) throw ApiProblems.Validation("dryGrams", "Give the dry glaze per cup in grams, above 0.");
        if (water < 0 || water > 100_000) throw ApiProblems.Validation("waterGrams", "Give the water per cup in grams, 0 or more.");
        var blend = NewBlend(input);
        var name = string.IsNullOrWhiteSpace(request.Name) ? $"{baseGlaze.Code}: {blend.Kind} of {string.Join(", ", blend.Materials)}" : request.Name.Trim();
        if (name.Length > 180) throw ApiProblems.Validation("name", "Keep the name to 180 characters.");

        var now = DateTimeOffset.UtcNow;
        var experiment = new Experiment
        {
            Id = Guid.CreateVersion7(), Name = name, BaseGlazeId = baseGlaze.Id, ParticipantUserId = participant.Id, CupCount = blend.Cups.Count, DryGrams = dry, WaterGrams = water,
            TilesPerStep = TilesPerStep(request.TilesPerStep), ClayBodiesJson = JsonSerializer.Serialize(ClayBodies(request.ClayBodies), Json),
            MinReserveGrams = 0, Kind = blend.Kind, CreatedBy = adminId, CreatedAt = now, UpdatedAt = now
        };
        await AssignRecipesAsync(experiment, baseGlaze, blend, cancellationToken);
        experiment.BlendJson = JsonSerializer.Serialize(blend, Json);
        db.Experiments.Add(experiment);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Admin {AdminId} set up a {Kind} blend {ExperimentId} on {Base} for {UserId}: {Cups} cups, {Reused} recipes reused", adminId, blend.Kind, experiment.Id,
            baseGlaze.Code, participant.Id, blend.Cups.Count, blend.Cups.Count(c => c.Reused));
        return await GetAsync(experiment.Id, null, cancellationToken);
    }

    /// <summary>
    /// A new blend design for an experiment none of whose cups is mixed yet: its own recipes are deleted (their codes stay
    /// taken) and the cups get new ones; recipes it reused are left as they were.
    /// </summary>
    private async Task ReplaceBlendAsync(Experiment experiment, BlendInput input, Guid adminId, CancellationToken cancellationToken)
    {
        RequireBlend(experiment);
        var old = BlendOf(experiment);
        if (old.Cups.Any(c => c.MixedAt is not null))
            throw ApiProblems.Conflict("blend_started", "Cups of this blend are already mixed, so its design stays as it is. Set up a new experiment instead.");
        var blend = NewBlend(input);
        var now = DateTimeOffset.UtcNow;
        var own = old.Cups.Where(c => !c.Reused && c.RecipeId is not null).Select(c => c.RecipeId!.Value).ToList();
        foreach (var recipe in await db.Recipes.Where(r => own.Contains(r.Id)).ToListAsync(cancellationToken))
            await labCodes.DeleteRecipeAsync(recipe, adminId, now, cancellationToken);
        await db.SaveChangesAsync(cancellationToken); // so the deleted recipes aren't offered for reuse
        await AssignRecipesAsync(experiment, experiment.BaseGlaze, blend, cancellationToken);
        experiment.Kind = blend.Kind;
        experiment.CupCount = blend.Cups.Count;
        experiment.BlendJson = JsonSerializer.Serialize(blend, Json);
    }

    /// <summary>
    /// The participant has mixed the cup and dipped its tiles: one tile task per clay body, already made, waiting for the
    /// admin's check and then a photo, as with the line blend. Saying it twice changes nothing.
    /// </summary>
    public async Task<ExperimentDto> MixCupAsync(Guid id, int cupNumber, Guid userId, bool isAdmin, CancellationToken cancellationToken)
    {
        var experiment = await FindAsync(id, isAdmin ? null : userId, cancellationToken);
        RequireBlend(experiment);
        var blend = BlendOf(experiment);
        var cup = blend.Cups.FirstOrDefault(c => c.Number == cupNumber) ?? throw ApiProblems.Validation("cup", $"There is no cup {cupNumber} in this blend.");
        if (cup.MixedAt is not null) return await GetAsync(id, null, cancellationToken);
        if (cup.RecipeId is not { } recipeId) throw ApiProblems.Conflict("cup_without_recipe", $"Cup {cupNumber} has no recipe code yet.");

        var now = DateTimeOffset.UtcNow;
        foreach (var clayBody in (JsonSerializer.Deserialize<List<string>>(experiment.ClayBodiesJson, Json) ?? []).Distinct())
        {
            var task = new TileTask
            {
                Id = Guid.CreateVersion7(), RecipeId = recipeId, ClayBody = clayBody, AssignedUserId = experiment.ParticipantUserId, AssignedAt = experiment.CreatedAt,
                StartedAt = now, DoneAt = now, CreatedBy = userId, CreatedAt = now, UpdatedAt = now
            };
            task.Events.Add(TileTaskService.Event(task, TileTaskEventKind.Assigned, userId, now, toUserId: experiment.ParticipantUserId, note: $"{experiment.Name}, cup {cup.Number}"));
            task.Events.Add(TileTaskService.Event(task, TileTaskEventKind.MarkedDone, userId, now, note: $"Mixed and dipped from cup {cup.Number}"));
            db.TileTasks.Add(task);
            cup.TaskIds.Add(task.Id);
        }
        cup.MixedAt = now;
        cup.MixedBy = userId;
        experiment.BlendJson = JsonSerializer.Serialize(blend, Json);
        experiment.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Blend {ExperimentId}: cup {Cup} ({Code}) mixed and dipped by {UserId}", experiment.Id, cup.Number, cup.RecipeCode, userId);
        return await GetAsync(id, null, cancellationToken);
    }

    /// <summary>Takes back "mixed and dipped" said by mistake: its tiles are removed, as long as the admin hasn't checked one and none has a photo.</summary>
    public async Task<ExperimentDto> UnmixCupAsync(Guid id, int cupNumber, Guid userId, bool isAdmin, CancellationToken cancellationToken)
    {
        var experiment = await FindAsync(id, isAdmin ? null : userId, cancellationToken);
        RequireBlend(experiment);
        var blend = BlendOf(experiment);
        var cup = blend.Cups.FirstOrDefault(c => c.Number == cupNumber) ?? throw ApiProblems.Validation("cup", $"There is no cup {cupNumber} in this blend.");
        if (cup.MixedAt is null) return await GetAsync(id, null, cancellationToken);
        var tasks = await db.TileTasks.Include(t => t.Events).Where(t => cup.TaskIds.Contains(t.Id)).ToListAsync(cancellationToken);
        if (tasks.Any(t => t.ApprovedAt is not null) || await db.Uploads.AnyAsync(u => u.TileTaskId != null && cup.TaskIds.Contains(u.TileTaskId.Value), cancellationToken))
            throw ApiProblems.Conflict("cup_checked", $"Cup {cupNumber}'s tiles are already checked or photographed, so it stays mixed.");
        db.TileTasks.RemoveRange(tasks);
        cup.MixedAt = null;
        cup.MixedBy = null;
        cup.TaskIds = [];
        experiment.BlendJson = JsonSerializer.Serialize(blend, Json);
        experiment.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, null, cancellationToken);
    }

    private async Task<BlendDto> BlendDtoAsync(Experiment e, CancellationToken cancellationToken)
    {
        var blend = BlendOf(e);
        var mixers = blend.Cups.Where(c => c.MixedBy is not null).Select(c => c.MixedBy!.Value).Distinct().ToList();
        var names = mixers.Count == 0 ? [] : await db.Users.AsNoTracking().Where(u => mixers.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Username, cancellationToken);
        var cups = blend.Cups.Select(c => new BlendCupDto(c.Number, c.Row, c.Column,
            blend.Materials.Select((m, i) => (m, p: c.Percents[i])).Where(x => x.p > 0).Select(x => new BlendShareDto(x.m, x.p, Grams(e.DryGrams * x.p / 100))).ToList(),
            c.RecipeId, c.RecipeCode, c.RecipeName, c.Reused, c.MixedAt, c.MixedBy is { } by ? names.GetValueOrDefault(by) : null)).ToList();
        return new BlendDto(blend.Kind, blend.Materials, blend.TotalPercent, blend.Size, cups, blend.Cups.Count(c => c.MixedAt is not null));
    }
}
