using System.Text.Json;
using Glazion.Api.Chat;
using Glazion.Api.Chemistry;
using Glazion.Api.Data;
using Glazion.Api.Domain;
using Glazion.Api.Indexing;
using Glazion.Api.Infrastructure;
using Glazion.Api.Retrieval;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Glazion.Api.Tests;

public sealed class ColourantTests
{
    internal static ChemistryData Data() => new(TestChemistry.Oxides,
    [
        TestChemistry.M("Custer Feldspar", new Dictionary<string, double> { ["SiO2"] = 68.5, ["Al2O3"] = 17, ["K2O"] = 10, ["Na2O"] = 3, ["CaO"] = 0.3 }),
        TestChemistry.M("Silica", new Dictionary<string, double> { ["SiO2"] = 100 }),
        TestChemistry.M("Whiting", new Dictionary<string, double> { ["CaO"] = 56 }, 44),
        TestChemistry.M("Kaolin", new Dictionary<string, double> { ["SiO2"] = 47.29, ["Al2O3"] = 40.21 }, 12.5),
        TestChemistry.M("Mason Stain 6000", new Dictionary<string, double>()),
        TestChemistry.M("Mason Stain 6001", new Dictionary<string, double>())
    ], []);

    internal static readonly (string Name, double Amount)[] Base = [("Custer Feldspar", 40), ("Silica", 30), ("Whiting", 20), ("Kaolin", 10)];

    internal static IReadOnlyList<RecipeRowInput> Rows(params (string Name, double Amount)[] additions) =>
        Base.Concat(additions).Select(r => TestChemistry.Row(r.Name, r.Amount)).ToList();

    [Fact]
    public void Stains_are_measured_per_hundred_parts_of_the_analysed_base()
    {
        var data = Data();
        var result = GlazeChemistry.CalculateRecipe(Rows(("Mason Stain 6001", 2.5)), data)!;

        var mix = Colourants.FromLines(result.Lines, data);

        var stain = Assert.Single(mix);
        Assert.Equal(("mason-stain-6001", "Mason Stain 6001", 2.5), (stain.MaterialId, stain.Name, stain.PercentOfBase));
        Assert.Empty(Colourants.FromLines(GlazeChemistry.CalculateRecipe(Rows(), data)!.Lines, data));
    }

    [Fact]
    public void Stains_do_not_change_the_umf_which_is_why_they_are_compared_separately()
    {
        var data = Data();
        var plain = GlazeChemistry.CalculateRecipe(Rows(), data)!.Chem.Umf;
        var stained = GlazeChemistry.CalculateRecipe(Rows(("Mason Stain 6001", 10)), data)!.Chem.Umf;
        Assert.All(plain, kv => Assert.Equal(kv.Value, stained[kv.Key], 12));
    }

    [Theory]
    [InlineData(2.5, 2.5, 1.0)]
    [InlineData(2.5, 5.0, 0.5)]
    [InlineData(5.0, 2.5, 0.5)]
    public void The_same_stain_scores_by_how_close_the_amounts_are(double query, double tile, double expected)
    {
        var a = new[] { new Colourant("mason-stain-6001", "Mason Stain 6001", query) };
        var b = new[] { new Colourant("mason-stain-6001", "Mason Stain 6001", tile) };
        Assert.Equal(expected, Colourants.Similarity(a, b), 9);
    }

    [Fact]
    public void A_different_stain_or_none_scores_zero_and_two_plain_glazes_match()
    {
        var pink = new[] { new Colourant("mason-stain-6000", "Mason Stain 6000", 5) };
        var rose = new[] { new Colourant("mason-stain-6001", "Mason Stain 6001", 5) };
        Assert.Equal(0, Colourants.Similarity(pink, rose));
        Assert.Equal(0, Colourants.Similarity(pink, []));
        Assert.Equal(1, Colourants.Similarity([], []));
    }

    [Fact]
    public void In_filters_match_any_element_of_a_list_field()
    {
        var metadata = new Dictionary<string, object> { ["colourants"] = new List<string> { "mason-stain-6000", "mason-stain-6001" }, ["tileVariant"] = "white" };
        Assert.True(VectorFilter.AnyOf("colourants", ["mason-stain-6001"]).Matches(metadata));
        Assert.False(VectorFilter.AnyOf("colourants", ["mason-stain-6020"]).Matches(metadata));
        Assert.True(VectorFilter.AnyOf("tileVariant", ["white"]).Matches(metadata));
    }

    [Fact]
    public void Pinecone_routes_chemistry_and_text_to_their_own_indexes()
    {
        var options = Options.Create(new VectorIndexOptions { Provider = "Pinecone", Pinecone = new PineconeOptions
        {
            ApiKey = "k", ChemistryIndexHost = "glazion-image-chemistry-abc.svc.aped-4627-b74a.pinecone.io", TextIndexHost = "https://glazion-image-text-def.svc.aped-4627-b74a.pinecone.io/"
        } });
        var index = new PineconeVectorIndex(new HttpClient(), options, NullLogger<PineconeVectorIndex>.Instance);

        Assert.Equal("https://glazion-image-chemistry-abc.svc.aped-4627-b74a.pinecone.io/", index.HostFor(VectorNamespaces.ImageChemistry("oxide-vector-v1")));
        Assert.Equal("https://glazion-image-text-def.svc.aped-4627-b74a.pinecone.io/", index.HostFor(VectorNamespaces.ImageText("text-embedding-3-small:2026-09")));
    }

    [Fact]
    public void Knowledge_reads_every_configured_namespace_and_index_once()
    {
        var chat = new ChatOptions { OpenAI = new ChatModelOptions { ApiKey = "sk" }, Knowledge = new KnowledgeOptions
        {
            Provider = "Pinecone", PineconeApiKey = "pc", PineconeIndexHost = "glazeai-2-vegi1sw.svc.aped-4627-b74a.pinecone.io",
            Namespaces = "glazes, firing ,", Sources = [new KnowledgeIndexSource { IndexHost = "https://more-knowledge.svc.pinecone.io", Namespace = "studio", EmbeddingModel = "text-embedding-3-large" },
                new KnowledgeIndexSource { IndexHost = "glazeai-2-vegi1sw.svc.aped-4627-b74a.pinecone.io", Namespace = "glazes" }]
        } };
        var source = new PineconeKnowledgeSource(new HttpClient(), Options.Create(chat), NullLogger<PineconeKnowledgeSource>.Instance);

        Assert.True(source.IsConfigured);
        Assert.Equal(
        [
            ("https://glazeai-2-vegi1sw.svc.aped-4627-b74a.pinecone.io/", "", "text-embedding-3-small"),
            ("https://glazeai-2-vegi1sw.svc.aped-4627-b74a.pinecone.io/", "glazes", "text-embedding-3-small"),
            ("https://glazeai-2-vegi1sw.svc.aped-4627-b74a.pinecone.io/", "firing", "text-embedding-3-small"),
            ("https://more-knowledge.svc.pinecone.io/", "studio", "text-embedding-3-large")
        ], source.Targets());
    }
}

public sealed class ColourantSearchTests : IAsyncDisposable
{
    private readonly GlazionDbContext _db = new(new DbContextOptionsBuilder<GlazionDbContext>().UseInMemoryDatabase("colourant-search-" + Guid.NewGuid()).Options);
    private readonly InMemoryVectorIndex _index = new();
    private readonly HashingTextEmbeddingProvider _embeddings = new(Options.Create(new EmbeddingOptions()));
    private readonly ChemistryData _data = ColourantTests.Data();
    private readonly ChemistryDataProvider _chemistry;
    private readonly Guid _userId = Guid.NewGuid();

    public ColourantSearchTests() => _chemistry = new ChemistryDataProvider(_data);

    private RecipeImageSearchService Service() => new(_db, _index, _embeddings, new NoStorage(), Options.Create(new RetrievalOptions()), Options.Create(new IngestionOptions()), _chemistry, NullLogger<RecipeImageSearchService>.Instance);

    private async Task<Recipe> RecipeAsync(string name, params (string Name, double Amount)[] additions)
    {
        var rows = ColourantTests.Base.Concat(additions).Select(r => new { rawName = r.Name, amount = r.Amount, unit = "%" }).ToList();
        var recipe = new Recipe { Id = Guid.CreateVersion7(), Name = name, SourceType = RecipeSourceType.Imported, RecipeJson = JsonSerializer.Serialize(new { full = rows }) };
        var result = GlazeChemistry.CalculateRecipe(UmfCalculationService.RowsFromRecipe(recipe), _data)!;
        var snapshot = new RecipeCalculationResult
        {
            Id = Guid.CreateVersion7(), RecipeId = recipe.Id, CalculationProfile = GlazeChemistry.CalculationProfile, CalculationVersion = GlazeChemistry.CalculationVersion,
            MaterialAnalysisVersion = "test", ChemistrySchemaVersion = ChemistrySchema.Version, InputHash = Guid.NewGuid().ToString("N"),
            UmfJson = JsonSerializer.Serialize(result.Chem.Umf), InputJson = JsonSerializer.Serialize(new { lines = result.Lines }, new JsonSerializerOptions(JsonSerializerDefaults.Web))
        };
        _db.Recipes.Add(recipe);
        _db.RecipeCalculationResults.Add(snapshot);
        await _db.SaveChangesAsync();
        _snapshots[recipe.Id] = snapshot.Id;
        return recipe;
    }

    private readonly Dictionary<Guid, Guid> _snapshots = new();

    private async Task<ImageAsset> TileAsync(Recipe recipe)
    {
        var asset = new ImageAsset
        {
            Id = Guid.CreateVersion7(), SourceType = ImageSourceType.Import, ImportRecordId = Guid.NewGuid(), OriginalKey = $"prod/originals/default/imports/b/{Guid.NewGuid():N}/source.jpg",
            DeclaredContentType = "image/jpeg", DeclaredSizeBytes = 1, TileVariantKey = "white", ConeMin = 6, ConeMax = 6, Atmosphere = "oxidation",
            QualityStatus = QualityStatus.Passed, ApprovalStatus = ApprovalStatus.Approved, SourceVersion = 1,
            ChemistryStatus = ChemistryStatus.Linked, CalculationResultId = _snapshots[recipe.Id]
        };
        _db.ImageAssets.Add(asset);
        _db.RecipeImages.Add(new RecipeImage { RecipeId = recipe.Id, ImageId = asset.Id, Verified = true });
        await _db.SaveChangesAsync();
        Assert.Equal(JobResultKind.Succeeded, (await new ImageIndexer(_db, _index, _embeddings, NullLogger<ImageIndexer>.Instance, _chemistry).SyncAsync(asset.Id, CancellationToken.None)).Kind);
        return asset;
    }

    private static RecipeImageSearchRequest Materials(params (string Name, double Amount)[] additions) =>
        new(new SearchQueryInput("raw_recipe", null, null, null, null, null, null, null,
                ColourantTests.Base.Concat(additions).Select(r => new RawMaterialInput(r.Name, (decimal)r.Amount, "%")).ToList()),
            new SearchFiringInput(6, 6, "oxidation", false), null, 5, false);

    [Fact]
    public async Task A_materials_search_finds_the_tile_with_the_same_stain_among_hundreds_with_the_same_umf()
    {
        _db.Users.Add(new AppUser { Id = _userId, Username = "potter", Role = UserRole.User });
        // 60 tiles of a different stain on the same base: identical UMF, so the plain chemistry lookup (50 candidates)
        // cannot tell them from the one we want.
        var shellPink = await RecipeAsync("Shell Pink 5%", ("Mason Stain 6000", 5));
        for (var i = 0; i < 60; i++) await TileAsync(shellPink);
        var rose25 = await RecipeAsync("Alpine Rose 2.5%", ("Mason Stain 6001", 2.5));
        var target = await TileAsync(rose25);
        var rose5 = await RecipeAsync("Alpine Rose 5%", ("Mason Stain 6001", 5));
        var rose5Tile = await TileAsync(rose5);
        var plain = await RecipeAsync("Base");
        var plainTile = await TileAsync(plain);

        var response = await Service().SearchAsync(Materials(("Mason Stain 6001", 2.5)), new SearchRequester(_userId, false), null, CancellationToken.None);

        // The materials were broken down into UMF, and the stain the UMF cannot see is reported.
        Assert.NotNull(response.Query.Umf);
        Assert.True(response.Query.Umf!["SiO2"] > 0);
        var stain = Assert.Single(response.Query.Colourants!);
        Assert.Equal(("mason-stain-6001", 2.5), (stain.MaterialId, stain.PercentOfBase));

        // Closest match: the tile with that exact stain and amount.
        Assert.Equal(target.Id, response.ClosestMatch!.ImageId);
        Assert.Equal(response.Items[0], response.ClosestMatch);
        Assert.Equal(1.0, response.ClosestMatch.ScoreBreakdown.ColourantSimilarity);
        Assert.Contains("colourants", response.ClosestMatch.MatchedFields);

        // Similar: one image per other recipe, best first, never the closest match's recipe.
        var similar = response.Similar!.Select(x => x.ImageId).ToList();
        Assert.Equal(rose5Tile.Id, similar[0]);
        Assert.Contains(plainTile.Id, similar);
        Assert.Single(similar, id => _db.RecipeImages.Any(r => r.ImageId == id && r.RecipeId == shellPink.Id));
        Assert.DoesNotContain(target.Id, similar);
        Assert.Equal(0.5, response.Similar![0].ScoreBreakdown.ColourantSimilarity);
        Assert.Contains(response.Similar![0].Limitations, l => l.StartsWith("Stains or other materials without an oxide analysis differ", StringComparison.Ordinal));
        Assert.Contains("no_oxide_analysis:Mason Stain 6001", response.Warnings);

        // A saved search comes back with the same closest match, suggestions and chemistry.
        var again = await Service().GetAsync(response.SearchId, new SearchRequester(_userId, false), CancellationToken.None);
        Assert.Equal(target.Id, again!.ClosestMatch!.ImageId);
        Assert.Equal(similar, again.Similar!.Select(x => x.ImageId));
        Assert.Equal(2.5, again.Query.Colourants!.Single().PercentOfBase);
        // Feedback is accepted on a suggestion too.
        await Service().RecordFeedbackAsync(new SearchFeedbackRequest(response.SearchId, similar[0], "relevant", null), new SearchRequester(_userId, false), CancellationToken.None);
    }

    [Fact]
    public async Task Index_documents_carry_the_tiles_stains_for_filtering()
    {
        var rose = await RecipeAsync("Alpine Rose 2.5%", ("Mason Stain 6001", 2.5));
        var tile = await TileAsync(rose);
        var record = await _db.IndexRecords.FirstAsync(x => x.EntityId == tile.Id);
        Assert.Contains("mason-stain-6001", record.MetadataJson);
        Assert.Equal("InMemory", record.VectorProvider);
    }

    public ValueTask DisposeAsync() => _db.DisposeAsync();

    private sealed class NoStorage : IR2ObjectStorage
    {
        public Task<PresignedUpload> CreatePutUrlAsync(string k, string t, IReadOnlyDictionary<string, string>? m, CancellationToken ct) => throw new NotSupportedException();
        public Task<Uri> CreateGetUrlAsync(string k, CancellationToken ct) => CreateGetUrlAsync(k, null, ct);
        public Task<Uri> CreateGetUrlAsync(string k, string? n, CancellationToken ct) => Task.FromResult(new Uri($"https://signed.example/{k}"));
        public Task<StoredObject?> HeadAsync(string k, CancellationToken ct) => throw new NotSupportedException();
        public Task<Stream> OpenReadAsync(string k, CancellationToken ct) => throw new NotSupportedException();
        public Task CopyAsync(string s, string d, CancellationToken ct) => throw new NotSupportedException();
        public Task DeleteAsync(string k, CancellationToken ct) => throw new NotSupportedException();
        public Task PutAsync(string k, byte[] c, string t, CancellationToken ct) => throw new NotSupportedException();
    }
}
