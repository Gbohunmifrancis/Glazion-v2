using Glazion.Api.Extensions;
using Glazion.Application.Common.Extensions;
using Glazion.Application.Common.Interfaces;
using Glazion.Domain.Entities;
using Glazion.Domain.Enums;
using Glazion.Infrastructure.Extensions;
using Glazion.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Serilog;

Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((ctx, services, cfg) => cfg
        .ReadFrom.Configuration(ctx.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console());

    // Application + Infrastructure
    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration);

    // API
    builder.Services.AddControllers();
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(c =>
    {
        c.SwaggerDoc("v2", new() { Title = "Glazion API", Version = "v2" });

        // JWT Bearer security definition — enables the Authorize button in Swagger UI
        c.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
        {
            Name = "Authorization",
            Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = Microsoft.OpenApi.Models.ParameterLocation.Header,
            Description = "Enter your JWT access token. Example: **Bearer eyJ...**"
        });
        c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
        {
            {
                new Microsoft.OpenApi.Models.OpenApiSecurityScheme
                {
                    Reference = new Microsoft.OpenApi.Models.OpenApiReference
                    {
                        Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                        Id = "Bearer"
                    }
                },
                Array.Empty<string>()
            }
        });
    });
    builder.Services.AddHealthChecks()
        .AddDbContextCheck<GlazionDbContext>("database");
    builder.Services.AddCors(opts =>
        opts.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

    // RFC 7807 ProblemDetails
    builder.Services.AddProblemDetails();
    builder.Services.AddApiServices();

    var app = builder.Build();

    app.UseSerilogRequestLogging(opts =>
    {
        // Never log Authorization header values
        opts.EnrichDiagnosticContext = (dc, ctx) =>
        {
            dc.Set("RequestPath", ctx.Request.Path);
            dc.Set("Method", ctx.Request.Method);
        };
    });

    app.UseExceptionHandler();
    app.UseStatusCodePages();
    app.UseCors();

    // Swagger — always enabled (secure your deploy endpoint in production via reverse proxy if needed)
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v2/swagger.json", "Glazion API v2");
        c.RoutePrefix = "swagger";
    });

    app.UseAuthentication();
    app.UseAuthorization();
    app.MapControllers();

    app.MapHealthChecks("/health/liveness");
    app.MapHealthChecks("/health/readiness");

    // Startup tasks
    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<GlazionDbContext>();
        if (builder.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
            await db.Database.MigrateAsync();

        await SeedAdminAsync(
            scope.ServiceProvider.GetRequiredService<IGlazionDbContext>(),
            scope.ServiceProvider.GetRequiredService<Glazion.Application.Common.Interfaces.IPasswordService>(),
            builder.Configuration);
    }

    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Glazion API terminated unexpectedly.");
}
finally
{
    await Log.CloseAndFlushAsync();
}

static async Task SeedAdminAsync(IGlazionDbContext db, IPasswordService passwords, IConfiguration configuration)
{
    var username = configuration["BootstrapAdmin:Username"];
    var password = configuration["BootstrapAdmin:Password"];
    var email = configuration["BootstrapAdmin:Email"];
    if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password)) return;
    if (await db.Users.AnyAsync(u => u.Role == UserRole.Admin)) return;

    var admin = AppUser.Create(username.Trim(), "Glazion Administrator", passwords.Hash(password), UserRole.Admin, email);
    db.Users.Add(admin);
    await db.SaveChangesAsync(default);
}
