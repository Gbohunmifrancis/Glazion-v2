using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Glazion.Infrastructure.Persistence;

/// <summary>
/// Design-time factory so 'dotnet ef migrations add' works from Glazion.Infrastructure.
/// </summary>
public sealed class GlazionDbContextFactory : IDesignTimeDbContextFactory<GlazionDbContext>
{
    public GlazionDbContext CreateDbContext(string[] args)
    {
        var config = new ConfigurationBuilder()
            .AddJsonFile(
                Path.Combine(
                    Directory.GetCurrentDirectory(),
                    "..",
                    "Glazion.Api",
                    "appsettings.json"),
                optional: true)
            .AddJsonFile(
                Path.Combine(
                    Directory.GetCurrentDirectory(),
                    "..",
                    "Glazion.Api",
                    "appsettings.Development.json"),
                optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = config.GetConnectionString("GlazionDb")
            ?? "Host=localhost;Port=5432;Database=glazion;Username=postgres;Password=postgres";

        var optionsBuilder = new DbContextOptionsBuilder<GlazionDbContext>();
        optionsBuilder.UseNpgsql(
            connectionString,
            npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory_Glazion", "glazion"));

        return new GlazionDbContext(optionsBuilder.Options);
    }
}
