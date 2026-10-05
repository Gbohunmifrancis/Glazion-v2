using Glazion.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Common.Interfaces;

public interface IGlazionDbContext
{
    DbSet<AppUser> Users { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<CaptureCode> CaptureCodes { get; }
    DbSet<TileVariant> TileVariants { get; }
    DbSet<InstructionVersion> InstructionVersions { get; }
    DbSet<Recipe> Recipes { get; }
    DbSet<CodeRecipe> CodeRecipes { get; }
    DbSet<Upload> Uploads { get; }
    DbSet<AuditEvent> AuditEvents { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
