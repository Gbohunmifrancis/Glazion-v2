using System.Text;
using Amazon.S3;
using Glazion.Application.Common.Interfaces;
using Glazion.Application.Features.Auth.Commands.Login;
using Glazion.Application.Features.Uploads.Options;
using Glazion.Infrastructure.Persistence;
using Glazion.Infrastructure.Services;
using Glazion.Infrastructure.Storage;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Glazion.Infrastructure.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Database
        var connectionString = configuration.GetConnectionString("GlazionDb")
            ?? throw new InvalidOperationException("ConnectionStrings:GlazionDb is required.");
        services.AddDbContext<GlazionDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory_Glazion", "glazion")));
        services.AddScoped<IGlazionDbContext>(sp => sp.GetRequiredService<GlazionDbContext>());

        // Services
        services.AddSingleton<IPasswordService, PasswordService>();
        services.AddSingleton<ITokenService, TokenService>();

        // R2 Storage
        services.Configure<R2Options>(configuration.GetSection("R2"));
        var r2 = configuration.GetSection("R2").Get<R2Options>() ?? new R2Options();
        var r2Config = new AmazonS3Config
        {
            ServiceURL = r2.ServiceUrl,
            AuthenticationRegion = "auto",
            ForcePathStyle = true
        };
        services.AddSingleton<IAmazonS3>(_ => new AmazonS3Client(
            r2.AccessKeyId ?? "not-configured",
            r2.SecretAccessKey ?? "not-configured",
            r2Config));
        services.AddScoped<IR2ObjectStorage, R2ObjectStorage>();

        // Options
        services.Configure<UploadPolicyOptions>(configuration.GetSection("Uploads"));
        services.Configure<JwtOptions>(configuration.GetSection("Jwt"));

        var jwtOptions = configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();

        // Auth
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidAudience = jwtOptions.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Secret))
                };
            });

        services.AddAuthorization();

        return services;
    }

    public static async Task ApplyMigrationsAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GlazionDbContext>();
        await db.Database.MigrateAsync();
    }
}
