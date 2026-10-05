using Glazion.Application.Common.Interfaces;
using Glazion.Domain.Entities;
using Glazion.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Infrastructure.Persistence;

public sealed class GlazionDbContext(DbContextOptions<GlazionDbContext> options)
    : DbContext(options), IGlazionDbContext
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<CaptureCode> CaptureCodes => Set<CaptureCode>();
    public DbSet<TileVariant> TileVariants => Set<TileVariant>();
    public DbSet<InstructionVersion> InstructionVersions => Set<InstructionVersion>();
    public DbSet<Recipe> Recipes => Set<Recipe>();
    public DbSet<CodeRecipe> CodeRecipes => Set<CodeRecipe>();
    public DbSet<Upload> Uploads => Set<Upload>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("glazion");

        modelBuilder.Entity<AppUser>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Username).IsUnique();
            e.Property(x => x.Username).HasMaxLength(80).IsRequired();
            e.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.AccountStatus).HasConversion<string>().HasMaxLength(16);
            // Partial index for active users
            e.HasIndex(x => x.AccountStatus);
        });

        modelBuilder.Entity<RefreshToken>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => new { x.UserId, x.ExpiresAt });
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TileVariant>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Key).IsUnique();
            e.Property(x => x.Key).HasMaxLength(64).IsRequired();
            e.Property(x => x.Label).HasMaxLength(120).IsRequired();
        });

        modelBuilder.Entity<InstructionVersion>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.VersionTag).IsUnique();
            e.Property(x => x.VersionTag).HasMaxLength(32).IsRequired();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.ContentJson).HasColumnType("jsonb");
        });

        modelBuilder.Entity<CaptureCode>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.CodeHash).IsUnique();
            e.Property(x => x.Code).HasMaxLength(32).IsRequired();  // plain code stored for reference (GLZ-xxxxxx-xxxx)
            e.Property(x => x.CodeHash).HasMaxLength(64).IsRequired();
            e.Property(x => x.MaskedSuffix).HasMaxLength(8).IsRequired();
            e.Property(x => x.LabelPrefix).HasMaxLength(64);
            e.HasIndex(x => new { x.AssignedUserId, x.IsActive });
            e.HasOne(x => x.AssignedUser)
                .WithMany(x => x.AssignedCodes)
                .HasForeignKey(x => x.AssignedUserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.InstructionVersion)
                .WithMany()
                .HasForeignKey(x => x.InstructionVersionId)
                .OnDelete(DeleteBehavior.SetNull)
                .IsRequired(false);
            e.HasOne(x => x.DefaultTileVariant)
                .WithMany()
                .HasForeignKey(x => x.DefaultTileVariantId)
                .OnDelete(DeleteBehavior.SetNull)
                .IsRequired(false);
        });

        modelBuilder.Entity<Recipe>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(180).IsRequired();
            e.Property(x => x.RecipeJson).HasColumnType("jsonb");
            e.HasIndex(x => new { x.IsActive, x.Name });
        });

        modelBuilder.Entity<CodeRecipe>(e =>
        {
            e.HasKey(x => new { x.CaptureCodeId, x.RecipeId });
            e.HasOne(x => x.CaptureCode)
                .WithMany(x => x.Recipes)
                .HasForeignKey(x => x.CaptureCodeId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Recipe)
                .WithMany(x => x.Codes)
                .HasForeignKey(x => x.RecipeId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Upload>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OwnerUserId, x.CreatedAt });
            e.HasIndex(x => new { x.CaptureCodeId, x.Status, x.CreatedAt });
            e.HasIndex(x => x.ObjectKey).IsUnique();
            e.HasIndex(x => x.IdempotencyKey).IsUnique();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.ObjectKey).HasMaxLength(512).IsRequired();
            e.Property(x => x.ContentType).HasMaxLength(128).IsRequired();
            e.Property(x => x.IdempotencyKey).HasMaxLength(128).IsRequired();
            e.Property(x => x.ConcurrencyStamp).IsConcurrencyToken();
            e.HasOne(x => x.OwnerUser)
                .WithMany(x => x.Uploads)
                .HasForeignKey(x => x.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.CaptureCode)
                .WithMany(x => x.Uploads)
                .HasForeignKey(x => x.CaptureCodeId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Recipe)
                .WithMany()
                .HasForeignKey(x => x.RecipeId)
                .OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => x.RecipeId);
        });

        modelBuilder.Entity<AuditEvent>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.EntityType, x.EntityId });
            e.HasIndex(x => x.OccurredAt);
            e.Property(x => x.EntityType).HasMaxLength(64).IsRequired();
            e.Property(x => x.Action).HasMaxLength(64).IsRequired();
            e.Property(x => x.OldValueJson).HasColumnType("jsonb");
            e.Property(x => x.NewValueJson).HasColumnType("jsonb");
        });
    }
}
