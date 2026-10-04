using Amazon.S3;
using Glazion.Api.Chemistry;
using Glazion.Api.Data;
using Glazion.Api.Domain;
using Glazion.Api.Indexing;
using Glazion.Api.Infrastructure;
using Glazion.Api.Retrieval;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Serilog;

Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();
try
{
    var builder = WebApplication.CreateBuilder(args);
    builder.Host.UseSerilog((context, services, configuration) => configuration.ReadFrom.Configuration(context.Configuration).ReadFrom.Services(services).Enrich.FromLogContext().WriteTo.Console());

    builder.Services.Configure<R2Options>(builder.Configuration.GetSection("R2"));
    builder.Services.Configure<UploadOptions>(builder.Configuration.GetSection("Uploads"));
    builder.Services.Configure<Glazion.Api.Infrastructure.SessionOptions>(builder.Configuration.GetSection("Sessions"));
    builder.Services.Configure<IngestionOptions>(builder.Configuration.GetSection("Ingestion"));
    builder.Services.Configure<WorkerOptions>(builder.Configuration.GetSection("Worker"));
    builder.Services.Configure<VectorIndexOptions>(builder.Configuration.GetSection("VectorIndex"));
    builder.Services.Configure<EmbeddingOptions>(builder.Configuration.GetSection("Embeddings"));
    builder.Services.Configure<RetrievalOptions>(builder.Configuration.GetSection("Retrieval"));
    builder.Services.Configure<FeatureOptions>(builder.Configuration.GetSection("Features"));
    builder.Services.Configure<ChemistryOptions>(builder.Configuration.GetSection("Chemistry"));
    var connectionString = builder.Configuration.GetConnectionString("GlazionDb") ?? throw new InvalidOperationException("ConnectionStrings:GlazionDb is required.");
    builder.Services.AddDbContext<GlazionDbContext>(options => options.UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory_Glazion")));

    builder.Services.AddSingleton<IPasswordService, PasswordService>();
    builder.Services.AddScoped<IR2ObjectStorage, R2ObjectStorage>();
    builder.Services.AddScoped<IImageIngestionService, ImageIngestionService>();
    builder.Services.AddScoped<ImageApprovalService>();
    builder.Services.AddScoped<LabCodeService>();
    builder.Services.AddScoped<RecipeImageSearchService>();
    builder.Services.AddSingleton<ChemistryDataProvider>();
    builder.Services.AddScoped<UmfCalculationService>();
    builder.Services.AddScoped<IJobHandler, ImageValidateHandler>();
    builder.Services.AddScoped<IJobHandler, IndexImageUpsertHandler>();
    builder.Services.AddScoped<IJobHandler, IndexImageRemoveHandler>();
    if (string.Equals(builder.Configuration["Embeddings:Provider"], "OpenAI", StringComparison.OrdinalIgnoreCase))
        builder.Services.AddHttpClient<ITextEmbeddingProvider, OpenAiCompatibleTextEmbeddingProvider>(client => client.Timeout = TimeSpan.FromSeconds(60));
    else
        builder.Services.AddSingleton<ITextEmbeddingProvider, HashingTextEmbeddingProvider>();
    if (builder.Configuration.GetValue("Worker:Enabled", true)) builder.Services.AddHostedService<JobWorker>();
    if (string.Equals(builder.Configuration["VectorIndex:Provider"], "Pinecone", StringComparison.OrdinalIgnoreCase))
        builder.Services.AddHttpClient<IVectorIndex, PineconeVectorIndex>(client => client.Timeout = TimeSpan.FromSeconds(30));
    else
        builder.Services.AddSingleton<IVectorIndex, InMemoryVectorIndex>();
    var r2 = builder.Configuration.GetSection("R2").Get<R2Options>() ?? new R2Options();
    var r2Config = new AmazonS3Config { ServiceURL = string.IsNullOrWhiteSpace(r2.ServiceUrl) ? "http://127.0.0.1:9000" : r2.ServiceUrl, AuthenticationRegion = r2.Region, ForcePathStyle = true };
    builder.Services.AddSingleton<IAmazonS3>(_ => new AmazonS3Client(r2.AccessKey ?? "not-configured", r2.SecretKey ?? "not-configured", r2Config));

    builder.Services.AddAuthentication("Session").AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>("Session", _ => { });
    builder.Services.AddAuthorization();
    builder.Services.AddControllers().AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen();
    builder.Services.AddHealthChecks();
    builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

    var app = builder.Build();
    app.UseSerilogRequestLogging();
    app.UseCors();
    if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }
    app.UseAuthentication();
    app.UseAuthorization();
    app.MapControllers();
    app.MapGet("/health", async (GlazionDbContext db, CancellationToken cancellationToken) =>
    {
        try
        {
            await db.Database.CanConnectAsync(cancellationToken);
            return Results.Ok(new { status = "healthy", timestamp = DateTimeOffset.UtcNow });
        }
        catch (Exception ex)
        {
            return Results.Problem(title: "Database unavailable", statusCode: StatusCodes.Status503ServiceUnavailable, detail: ex.Message);
        }
    });

    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<GlazionDbContext>();
        if (builder.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup")) await db.Database.MigrateAsync();
        await BootstrapAdminAsync(db, scope.ServiceProvider.GetRequiredService<IPasswordService>(), builder.Configuration);
        await RehydrateInMemoryIndexAsync(db, scope.ServiceProvider.GetRequiredService<IVectorIndex>(), builder.Configuration);
    }

    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Glazion API terminated unexpectedly");
}
finally { await Log.CloseAndFlushAsync(); }

// The in-memory vector index lives in this process only and starts empty, while IndexRecords persist. Re-queue sync
// for every approved image so local search matches the manifest. A durable provider (Pinecone) never needs this.
static async Task RehydrateInMemoryIndexAsync(GlazionDbContext db, IVectorIndex index, IConfiguration configuration)
{
    if (index is not InMemoryVectorIndex || !configuration.GetValue("Worker:Enabled", true)) return;
    var ids = await db.ImageAssets.Where(x => x.ApprovalStatus == ApprovalStatus.Approved && x.QualityStatus != QualityStatus.Failed).Select(x => x.Id).ToListAsync();
    foreach (var id in ids) await IndexJobs.EnqueueUpsertAsync(db, id, CancellationToken.None);
    await db.SaveChangesAsync();
    if (ids.Count > 0) Log.Information("In-memory vector index: re-queued index sync for {Count} approved images", ids.Count);
}

static async Task BootstrapAdminAsync(GlazionDbContext db, IPasswordService passwords, IConfiguration configuration)
{
    var username = configuration["BootstrapAdmin:Username"];
    var password = configuration["BootstrapAdmin:Password"];
    if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password)) return;
    if (await db.Users.AnyAsync(x => x.Role == UserRole.Admin)) return;
    db.Users.Add(new AppUser { Id = Guid.NewGuid(), Username = username.Trim(), DisplayName = "Glazion Administrator", PasswordHash = passwords.Hash(password), Role = UserRole.Admin });
    await db.SaveChangesAsync();
}
