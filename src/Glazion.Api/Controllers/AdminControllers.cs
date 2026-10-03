using System.Security.Claims;
using System.Text.Json;
using Glazion.Api.Contracts;
using Glazion.Api.Data;
using Glazion.Api.Domain;
using Glazion.Api.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Glazion.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(GlazionDbContext db, IPasswordService passwords, IOptions<Glazion.Api.Infrastructure.SessionOptions> sessionOptions) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        ContractValidation.ValidateCredentials(request.Username, request.Password);
        var user = await db.Users.SingleOrDefaultAsync(x => x.Username == request.Username.Trim(), cancellationToken);
        if (user is null || !user.IsActive || !passwords.Verify(request.Password, user.PasswordHash)) return Unauthorized(new { error = "Invalid username or password." });

        var token = TokenService.CreateToken();
        var expires = DateTimeOffset.UtcNow.AddHours(sessionOptions.Value.LifetimeHours);
        db.Sessions.Add(new UserSession { Id = Guid.NewGuid(), UserId = user.Id, TokenHash = TokenService.HashToken(token), ExpiresAt = expires });
        await db.SaveChangesAsync(cancellationToken);
        return Ok(new LoginResponse(token, expires, user.Id, user.Username, user.Role));
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var sessions = await db.Sessions.Where(x => x.UserId == userId && x.RevokedAt == null).ToListAsync(cancellationToken);
        foreach (var session in sessions) session.RevokedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}

[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "Admin")]
public sealed class AdminController(GlazionDbContext db, IPasswordService passwords, LabCodeService labCodes) : ControllerBase
{
    [HttpGet("overview")]
    public async Task<ActionResult<AdminOverviewResponse>> Overview(CancellationToken cancellationToken) => Ok(new AdminOverviewResponse(
        await db.Users.CountAsync(cancellationToken),
        await db.CaptureCodes.CountAsync(x => x.IsActive && (x.ExpiresAt == null || x.ExpiresAt > DateTimeOffset.UtcNow), cancellationToken),
        await db.Recipes.CountAsync(x => x.IsActive, cancellationToken),
        await db.Uploads.CountAsync(cancellationToken),
        await db.Uploads.CountAsync(x => x.Status == UploadStatus.AwaitingUpload || x.Status == UploadStatus.Uploaded || x.Status == UploadStatus.Validating || x.Status == UploadStatus.NeedsReview, cancellationToken)));

    [HttpPost("users")]
    public async Task<ActionResult<CreateUserResponse>> CreateUser(CreateUserRequest request, CancellationToken cancellationToken)
    {
        ContractValidation.ValidateCredentials(request.Username, request.Password);
        var username = request.Username.Trim();
        if (await db.Users.AnyAsync(x => x.Username == username, cancellationToken)) return Conflict(new { error = "Username already exists." });
        var user = new AppUser { Id = Guid.NewGuid(), Username = username, DisplayName = request.DisplayName.Trim(), PasswordHash = passwords.Hash(request.Password), Role = UserRole.User };
        if (!string.IsNullOrWhiteSpace(request.ParticipantCode))
        {
            try { await labCodes.AssignParticipantCodeAsync(user, request.ParticipantCode, cancellationToken); }
            catch (LabCodeException ex) { return StatusCode(ex.StatusCode, new { error = ex.Message, code = ex.Code }); }
        }
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);
        return Created($"/api/v1/admin/users/{user.Id}", ToUser(user));
    }

    [HttpPatch("users/{userId:guid}")]
    public async Task<ActionResult<CreateUserResponse>> UpdateUser(Guid userId, UpdateUserRequest request, CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == userId, cancellationToken);
        if (user is null) return NotFound();
        if (!string.IsNullOrWhiteSpace(request.ParticipantCode))
        {
            try { await labCodes.AssignParticipantCodeAsync(user, request.ParticipantCode, cancellationToken); }
            catch (LabCodeException ex) { return StatusCode(ex.StatusCode, new { error = ex.Message, code = ex.Code }); }
        }
        if (!string.IsNullOrWhiteSpace(request.DisplayName)) user.DisplayName = request.DisplayName.Trim();
        if (request.IsActive is { } active && user.Role != UserRole.Admin) user.IsActive = active;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Ok(ToUser(user));
    }

    // ---- Base-glaze register and coded variations (docs/lab-code-naming.md) ----

    [HttpPost("base-glazes")]
    public async Task<ActionResult<BaseGlazeResponse>> RegisterBase(RegisterBaseGlazeRequest request, CancellationToken cancellationToken)
    {
        AppUser? owner = null;
        if (request.UserId is { } id) owner = await db.Users.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        else if (!string.IsNullOrWhiteSpace(request.ParticipantCode)) owner = await db.Users.SingleOrDefaultAsync(x => x.ParticipantCode == LabCode.NormalizeParticipant(request.ParticipantCode), cancellationToken);
        if (owner is null) return BadRequest(new { error = "Provide the participantCode (e.g. A03) or userId of an existing participant.", code = "participant_not_found" });
        try
        {
            var entity = await labCodes.RegisterBaseAsync(owner, request.Name, request.Description, request.Formulation ?? [], request.DerivedFromBaseCode, request.ChangeNote, User.GetUserId(), cancellationToken);
            return Created($"/api/v1/admin/base-glazes/{entity.Code}", await LabCodeViews.BaseAsync(db, entity.Id, includeRecipes: false, cancellationToken));
        }
        catch (LabCodeException ex) { return StatusCode(ex.StatusCode, new { error = ex.Message, code = ex.Code }); }
    }

    [HttpGet("base-glazes")]
    public async Task<ActionResult<IReadOnlyCollection<BaseGlazeResponse>>> BaseGlazes([FromQuery] string? participantCode, CancellationToken cancellationToken)
    {
        var query = db.BaseGlazes.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(participantCode)) query = query.Where(x => x.ParticipantCode == LabCode.NormalizeParticipant(participantCode));
        var ids = await query.OrderBy(x => x.ParticipantCode).ThenBy(x => x.BaseNumber).Select(x => x.Id).Take(500).ToListAsync(cancellationToken);
        var result = new List<BaseGlazeResponse>(ids.Count);
        foreach (var id in ids) result.Add(await LabCodeViews.BaseAsync(db, id, includeRecipes: false, cancellationToken));
        return Ok(result);
    }

    [HttpGet("base-glazes/{code}")]
    public async Task<ActionResult<BaseGlazeResponse>> BaseGlaze(string code, CancellationToken cancellationToken)
    {
        var id = await db.BaseGlazes.AsNoTracking().Where(x => x.Code == code.Trim().ToUpperInvariant()).Select(x => (Guid?)x.Id).SingleOrDefaultAsync(cancellationToken);
        return id is null ? NotFound() : Ok(await LabCodeViews.BaseAsync(db, id.Value, includeRecipes: true, cancellationToken));
    }

    [HttpPost("base-glazes/{code}/recipes")]
    public async Task<ActionResult<RecipeResponse>> RegisterVariation(string code, RegisterVariationRequest request, CancellationToken cancellationToken)
    {
        var baseGlaze = await db.BaseGlazes.SingleOrDefaultAsync(x => x.Code == code.Trim().ToUpperInvariant(), cancellationToken);
        if (baseGlaze is null) return NotFound(new { error = $"Base {code} does not exist.", code = "base_not_found" });
        try
        {
            var recipe = await labCodes.RegisterVariationAsync(baseGlaze, request.Name, request.Description, request.Additions ?? [], baseGlaze.OwnerUserId, cancellationToken);
            return Created($"/api/v1/admin/recipes/by-code/{recipe.Code}", LabCodeViews.Recipe(recipe, baseGlaze.Code));
        }
        catch (LabCodeException ex) { return StatusCode(ex.StatusCode, new { error = ex.Message, code = ex.Code }); }
    }

    [HttpGet("recipes/by-code/{code}")]
    public async Task<ActionResult<RecipeResponse>> RecipeByCode(string code, CancellationToken cancellationToken)
    {
        var recipe = await labCodes.FindByCodeAsync(code, cancellationToken);
        return recipe is null ? NotFound() : Ok(LabCodeViews.Recipe(recipe, recipe.BaseGlaze?.Code));
    }

    /// <summary>Outcome and active flag only. The number and the formulation of a coded recipe are never edited.</summary>
    [HttpPatch("recipes/by-code/{code}")]
    public async Task<ActionResult<RecipeResponse>> UpdateRecipe(string code, UpdateRecipeRequest request, CancellationToken cancellationToken)
    {
        var recipe = await labCodes.FindByCodeAsync(code, cancellationToken);
        if (recipe is null) return NotFound();
        if (request.OutcomeNote is not null) recipe.OutcomeNote = request.OutcomeNote.Trim() is { Length: > 0 } note ? (note.Length > 500 ? note[..500] : note) : null;
        if (request.IsActive is { } active) recipe.IsActive = active;
        recipe.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Ok(LabCodeViews.Recipe(recipe, recipe.BaseGlaze?.Code));
    }

    [HttpPost("codes")]
    public async Task<ActionResult<CodeResponse>> CreateCode(CreateCodeRequest request, CancellationToken cancellationToken)
    {
        if (!await db.Users.AnyAsync(x => x.Id == request.UserId && x.Role == UserRole.User && x.IsActive, cancellationToken)) return BadRequest(new { error = "Active user not found." });
        var code = $"GLZ-{Random.Shared.Next(100000, 999999)}-{Random.Shared.Next(1000, 9999)}";
        var entity = new CaptureCode { Id = Guid.NewGuid(), Code = code, AssignedUserId = request.UserId, ExpiresAt = request.ExpiresAt };
        db.CaptureCodes.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return Created($"/api/v1/admin/codes/{entity.Id}", new CodeResponse(entity.Id, entity.Code, entity.AssignedUserId, entity.IsActive, entity.CreatedAt, entity.ExpiresAt));
    }

    [HttpPost("codes/{codeId:guid}/recipes")]
    public async Task<IActionResult> AssignRecipes(Guid codeId, AssignRecipesRequest request, CancellationToken cancellationToken)
    {
        var code = await db.CaptureCodes.SingleOrDefaultAsync(x => x.Id == codeId && x.IsActive, cancellationToken);
        if (code is null) return NotFound(new { error = "Active capture code not found." });
        var recipeIds = request.RecipeIds.Distinct().ToArray();
        var existing = await db.Recipes.Where(x => recipeIds.Contains(x.Id) && x.IsActive).Select(x => x.Id).ToListAsync(cancellationToken);
        if (existing.Count != recipeIds.Length) return BadRequest(new { error = "One or more recipes are not active." });
        await db.CodeRecipes.Where(x => x.CaptureCodeId == codeId).ExecuteDeleteAsync(cancellationToken);
        db.CodeRecipes.AddRange(existing.Select(recipeId => new CodeRecipe { CaptureCodeId = codeId, RecipeId = recipeId }));
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost("recipes")]
    public async Task<ActionResult<RecipeResponse>> CreateRecipe(CreateRecipeRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 180) return BadRequest(new { error = "Recipe name is required." });
        if (string.IsNullOrWhiteSpace(request.RecipeJson)) return BadRequest(new { error = "RecipeJson is required." });
        var entity = new Recipe { Id = Guid.NewGuid(), Name = request.Name.Trim(), Description = request.Description?.Trim() ?? string.Empty, RecipeJson = request.RecipeJson };
        db.Recipes.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return Created($"/api/v1/admin/recipes/{entity.Id}", ToRecipe(entity));
    }

    [HttpGet("users")]
    public async Task<ActionResult<IReadOnlyCollection<CreateUserResponse>>> Users(CancellationToken cancellationToken) => Ok(await db.Users.AsNoTracking().OrderBy(x => x.Username).Select(x => new CreateUserResponse(x.Id, x.Username, x.DisplayName, x.Role, x.CreatedAt, x.ParticipantCode, x.IsActive)).ToListAsync(cancellationToken));

    [HttpGet("recipes")]
    public async Task<ActionResult<IReadOnlyCollection<RecipeResponse>>> Recipes(CancellationToken cancellationToken) => Ok(await db.Recipes.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name).Select(x => new RecipeResponse(x.Id, x.Name, x.Description, x.RecipeJson, x.IsActive, x.Code, x.BaseGlaze != null ? x.BaseGlaze.Code : null, x.RecipeNumber, x.AdditionsJson, x.OutcomeNote)).ToListAsync(cancellationToken));

    private static RecipeResponse ToRecipe(Recipe x) => LabCodeViews.Recipe(x, x.BaseGlaze?.Code);
    private static CreateUserResponse ToUser(AppUser u) => new(u.Id, u.Username, u.DisplayName, u.Role, u.CreatedAt, u.ParticipantCode, u.IsActive);
}

[ApiController]
[Route("api/v1/me")]
[Authorize]
public sealed class MeController(GlazionDbContext db, LabCodeService labCodes) : ControllerBase
{
    [HttpGet("base-glazes")]
    public async Task<ActionResult<IReadOnlyCollection<BaseGlazeResponse>>> MyBases(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var ids = await db.BaseGlazes.AsNoTracking().Where(x => x.OwnerUserId == userId).OrderBy(x => x.BaseNumber).Select(x => x.Id).ToListAsync(cancellationToken);
        var result = new List<BaseGlazeResponse>(ids.Count);
        foreach (var id in ids) result.Add(await LabCodeViews.BaseAsync(db, id, includeRecipes: false, cancellationToken));
        return Ok(result);
    }

    [HttpPost("base-glazes")]
    public async Task<ActionResult<BaseGlazeResponse>> RegisterMyBase(RegisterBaseGlazeRequest request, CancellationToken cancellationToken)
    {
        var owner = await db.Users.SingleAsync(x => x.Id == User.GetUserId(), cancellationToken);
        try
        {
            var entity = await labCodes.RegisterBaseAsync(owner, request.Name, request.Description, request.Formulation ?? [], request.DerivedFromBaseCode, request.ChangeNote, owner.Id, cancellationToken);
            if (entity.DerivedFromBaseId is { } parentId && await db.BaseGlazes.AnyAsync(x => x.Id == parentId && x.OwnerUserId != owner.Id, cancellationToken))
            { /* deriving from another participant's base is allowed; the new base is still the caller's own register entry */ }
            return Created($"/api/v1/me/base-glazes/{entity.Code}", await LabCodeViews.BaseAsync(db, entity.Id, includeRecipes: false, cancellationToken));
        }
        catch (LabCodeException ex) { return StatusCode(ex.StatusCode, new { error = ex.Message, code = ex.Code }); }
    }

    [HttpGet("base-glazes/{code}")]
    public async Task<ActionResult<BaseGlazeResponse>> MyBase(string code, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var id = await db.BaseGlazes.AsNoTracking().Where(x => x.Code == code.Trim().ToUpperInvariant() && x.OwnerUserId == userId).Select(x => (Guid?)x.Id).SingleOrDefaultAsync(cancellationToken);
        return id is null ? NotFound() : Ok(await LabCodeViews.BaseAsync(db, id.Value, includeRecipes: true, cancellationToken));
    }

    [HttpPost("base-glazes/{code}/recipes")]
    public async Task<ActionResult<RecipeResponse>> RegisterMyVariation(string code, RegisterVariationRequest request, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var baseGlaze = await db.BaseGlazes.SingleOrDefaultAsync(x => x.Code == code.Trim().ToUpperInvariant() && x.OwnerUserId == userId, cancellationToken);
        if (baseGlaze is null) return NotFound(new { error = $"Base {code} is not in your register.", code = "base_not_found" });
        try
        {
            var recipe = await labCodes.RegisterVariationAsync(baseGlaze, request.Name, request.Description, request.Additions ?? [], userId, cancellationToken);
            return Created($"/api/v1/me/recipes/by-code/{recipe.Code}", LabCodeViews.Recipe(recipe, baseGlaze.Code));
        }
        catch (LabCodeException ex) { return StatusCode(ex.StatusCode, new { error = ex.Message, code = ex.Code }); }
    }

    [HttpGet("recipes/by-code/{code}")]
    public async Task<ActionResult<RecipeResponse>> MyRecipeByCode(string code, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var recipe = await labCodes.FindByCodeAsync(code, cancellationToken);
        if (recipe is null) return NotFound();
        var permitted = recipe.OwnerUserId == userId || await db.CodeRecipes.AnyAsync(x => x.RecipeId == recipe.Id && x.CaptureCode.AssignedUserId == userId && x.CaptureCode.IsActive, cancellationToken);
        return permitted ? Ok(LabCodeViews.Recipe(recipe, recipe.BaseGlaze?.Code)) : NotFound();
    }

    [HttpGet("capture-context")]
    public async Task<ActionResult<CaptureContextResponse>> CaptureContext(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var code = await db.CaptureCodes.AsNoTracking().Where(x => x.AssignedUserId == userId && x.IsActive && (x.ExpiresAt == null || x.ExpiresAt > DateTimeOffset.UtcNow)).OrderByDescending(x => x.CreatedAt).FirstOrDefaultAsync(cancellationToken);
        if (code is null) return NotFound(new { error = "No active capture code assigned." });
        var recipes = await db.CodeRecipes.AsNoTracking().Where(x => x.CaptureCodeId == code.Id && x.Recipe.IsActive).OrderBy(x => x.Recipe.Name).Select(x => new RecipeResponse(x.Recipe.Id, x.Recipe.Name, x.Recipe.Description, x.Recipe.RecipeJson, x.Recipe.IsActive, x.Recipe.Code, x.Recipe.BaseGlaze != null ? x.Recipe.BaseGlaze.Code : null, x.Recipe.RecipeNumber, x.Recipe.AdditionsJson, x.Recipe.OutcomeNote)).ToListAsync(cancellationToken);
        return Ok(new CaptureContextResponse(new CodeResponse(code.Id, code.Code, code.AssignedUserId, code.IsActive, code.CreatedAt, code.ExpiresAt), recipes));
    }

    [HttpGet("recipes")]
    public async Task<ActionResult<IReadOnlyCollection<RecipeResponse>>> Recipes(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        return Ok(await db.CodeRecipes.AsNoTracking().Where(x => x.CaptureCode.AssignedUserId == userId && x.CaptureCode.IsActive && x.Recipe.IsActive).OrderBy(x => x.Recipe.Name).Select(x => new RecipeResponse(x.Recipe.Id, x.Recipe.Name, x.Recipe.Description, x.Recipe.RecipeJson, x.Recipe.IsActive, x.Recipe.Code, x.Recipe.BaseGlaze != null ? x.Recipe.BaseGlaze.Code : null, x.Recipe.RecipeNumber, x.Recipe.AdditionsJson, x.Recipe.OutcomeNote)).ToListAsync(cancellationToken));
    }
}

public static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException());
    public static bool IsAdmin(this ClaimsPrincipal user) => user.IsInRole(UserRole.Admin.ToString());
}

public static class LabCodeViews
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static RecipeResponse Recipe(Recipe x, string? baseCode) => new(x.Id, x.Name, x.Description, x.RecipeJson, x.IsActive, x.Code, baseCode, x.RecipeNumber, x.AdditionsJson, x.OutcomeNote);

    public static async Task<BaseGlazeResponse> BaseAsync(GlazionDbContext db, Guid baseId, bool includeRecipes, CancellationToken cancellationToken)
    {
        var b = await db.BaseGlazes.AsNoTracking().Include(x => x.DerivedFromBase).SingleAsync(x => x.Id == baseId, cancellationToken);
        var recipesQuery = db.Recipes.AsNoTracking().Where(x => x.BaseGlazeId == baseId);
        var count = await recipesQuery.CountAsync(cancellationToken);
        var max = await recipesQuery.MaxAsync(x => x.RecipeNumber, cancellationToken) ?? 0;
        var recipes = includeRecipes ? (await recipesQuery.OrderBy(x => x.RecipeNumber).ToListAsync(cancellationToken)).Select(r => Recipe(r, b.Code)).ToList() : null;
        var formulation = JsonSerializer.Deserialize<List<MaterialRow>>(b.FormulationJson, Json) ?? [];
        return new BaseGlazeResponse(b.Id, b.Code, b.ParticipantCode, b.BaseNumber, b.Name, b.Description, formulation, b.DerivedFromBase?.Code, b.ChangeNote, count, max >= LabCode.MaxRecipeNumber ? null : max + 1, b.CreatedAt, recipes);
    }
}
