using System.Security.Claims;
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
public sealed class AdminController(GlazionDbContext db, IPasswordService passwords) : ControllerBase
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
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);
        return Created($"/api/v1/admin/users/{user.Id}", new CreateUserResponse(user.Id, user.Username, user.DisplayName, user.Role, user.CreatedAt));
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
    public async Task<ActionResult<IReadOnlyCollection<CreateUserResponse>>> Users(CancellationToken cancellationToken) => Ok(await db.Users.AsNoTracking().OrderBy(x => x.Username).Select(x => new CreateUserResponse(x.Id, x.Username, x.DisplayName, x.Role, x.CreatedAt)).ToListAsync(cancellationToken));

    [HttpGet("recipes")]
    public async Task<ActionResult<IReadOnlyCollection<RecipeResponse>>> Recipes(CancellationToken cancellationToken) => Ok(await db.Recipes.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name).Select(x => new RecipeResponse(x.Id, x.Name, x.Description, x.RecipeJson, x.IsActive)).ToListAsync(cancellationToken));

    private static RecipeResponse ToRecipe(Recipe x) => new(x.Id, x.Name, x.Description, x.RecipeJson, x.IsActive);
}

[ApiController]
[Route("api/v1/me")]
[Authorize]
public sealed class MeController(GlazionDbContext db) : ControllerBase
{
    [HttpGet("capture-context")]
    public async Task<ActionResult<CaptureContextResponse>> CaptureContext(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var code = await db.CaptureCodes.AsNoTracking().Where(x => x.AssignedUserId == userId && x.IsActive && (x.ExpiresAt == null || x.ExpiresAt > DateTimeOffset.UtcNow)).OrderByDescending(x => x.CreatedAt).FirstOrDefaultAsync(cancellationToken);
        if (code is null) return NotFound(new { error = "No active capture code assigned." });
        var recipes = await db.CodeRecipes.AsNoTracking().Where(x => x.CaptureCodeId == code.Id && x.Recipe.IsActive).OrderBy(x => x.Recipe.Name).Select(x => new RecipeResponse(x.Recipe.Id, x.Recipe.Name, x.Recipe.Description, x.Recipe.RecipeJson, x.Recipe.IsActive)).ToListAsync(cancellationToken);
        return Ok(new CaptureContextResponse(new CodeResponse(code.Id, code.Code, code.AssignedUserId, code.IsActive, code.CreatedAt, code.ExpiresAt), recipes));
    }

    [HttpGet("recipes")]
    public async Task<ActionResult<IReadOnlyCollection<RecipeResponse>>> Recipes(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        return Ok(await db.CodeRecipes.AsNoTracking().Where(x => x.CaptureCode.AssignedUserId == userId && x.CaptureCode.IsActive && x.Recipe.IsActive).OrderBy(x => x.Recipe.Name).Select(x => new RecipeResponse(x.Recipe.Id, x.Recipe.Name, x.Recipe.Description, x.Recipe.RecipeJson, x.Recipe.IsActive)).ToListAsync(cancellationToken));
    }
}

public static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException());
    public static bool IsAdmin(this ClaimsPrincipal user) => user.IsInRole(UserRole.Admin.ToString());
}
