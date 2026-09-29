using Glazion.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Api.Data;

public sealed class GlazionDbContext(DbContextOptions<GlazionDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<UserSession> Sessions => Set<UserSession>();
    public DbSet<CaptureCode> CaptureCodes => Set<CaptureCode>();
    public DbSet<Recipe> Recipes => Set<Recipe>();
    public DbSet<CodeRecipe> CodeRecipes => Set<CodeRecipe>();
    public DbSet<Upload> Uploads => Set<Upload>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("glazion");

        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.Username).IsUnique();
            entity.Property(x => x.Username).HasMaxLength(80).IsRequired();
            entity.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
            entity.Property(x => x.Role).HasConversion<string>().HasMaxLength(16);
        });

        modelBuilder.Entity<UserSession>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.TokenHash).IsUnique();
            entity.HasIndex(x => new { x.UserId, x.ExpiresAt });
            entity.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CaptureCode>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Code).HasMaxLength(64).IsRequired();
            entity.HasOne(x => x.AssignedUser).WithMany(x => x.AssignedCodes).HasForeignKey(x => x.AssignedUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Recipe>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(180).IsRequired();
            entity.Property(x => x.RecipeJson).HasColumnType("jsonb");
        });

        modelBuilder.Entity<CodeRecipe>(entity =>
        {
            entity.HasKey(x => new { x.CaptureCodeId, x.RecipeId });
            entity.HasOne(x => x.CaptureCode).WithMany(x => x.Recipes).HasForeignKey(x => x.CaptureCodeId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Recipe).WithMany(x => x.Codes).HasForeignKey(x => x.RecipeId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Upload>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.OwnerUserId, x.CreatedAt });
            entity.HasIndex(x => new { x.CaptureCodeId, x.Status, x.CreatedAt });
            entity.HasIndex(x => x.ObjectKey).IsUnique();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            entity.Property(x => x.ObjectKey).HasMaxLength(512).IsRequired();
            entity.Property(x => x.ContentType).HasMaxLength(128).IsRequired();
            entity.Property(x => x.ConcurrencyStamp).IsConcurrencyToken();
            entity.HasOne(x => x.OwnerUser).WithMany(x => x.Uploads).HasForeignKey(x => x.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.CaptureCode).WithMany(x => x.Uploads).HasForeignKey(x => x.CaptureCodeId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
