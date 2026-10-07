using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace Glazion.Api.Chat;

public sealed record KnowledgeMatch(string Id, string Title, string Text, double Score);

/// <summary>Finds pottery knowledge entries relevant to a question. Read only.</summary>
public interface IKnowledgeSource
{
    bool IsConfigured { get; }
    Task<IReadOnlyList<KnowledgeMatch>> SearchAsync(string question, CancellationToken cancellationToken);
}

public sealed class NoKnowledgeSource : IKnowledgeSource
{
    public bool IsConfigured => false;
    public Task<IReadOnlyList<KnowledgeMatch>> SearchAsync(string question, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<KnowledgeMatch>>([]);
}

/// <summary>
/// The first build's knowledge base in Pinecone: embed the question with the same OpenAI model the entries were built
/// with, query the index, and read each entry's title and body from its metadata. Never writes to the index.
/// A failure returns no matches (the answer is then marked low confidence) instead of failing the chat.
/// </summary>
public sealed class PineconeKnowledgeSource : IKnowledgeSource
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _http;
    private readonly KnowledgeOptions _options;
    private readonly string _embeddingBaseUrl;
    private readonly string _embeddingKey;
    private readonly ILogger<PineconeKnowledgeSource> _logger;

    public PineconeKnowledgeSource(HttpClient http, IOptions<ChatOptions> options, ILogger<PineconeKnowledgeSource> logger)
    {
        _http = http;
        _logger = logger;
        _options = options.Value.Knowledge;
        _embeddingBaseUrl = (string.IsNullOrWhiteSpace(_options.EmbeddingBaseUrl) ? options.Value.OpenAI.BaseUrl : _options.EmbeddingBaseUrl).TrimEnd('/');
        _embeddingKey = string.IsNullOrWhiteSpace(_options.EmbeddingApiKey) ? options.Value.OpenAI.ApiKey : _options.EmbeddingApiKey;
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.PineconeApiKey) && !string.IsNullOrWhiteSpace(_options.PineconeIndexHost) && !string.IsNullOrWhiteSpace(_embeddingKey);

    public async Task<IReadOnlyList<KnowledgeMatch>> SearchAsync(string question, CancellationToken cancellationToken)
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(question)) return [];
        try
        {
            var vector = await EmbedAsync(question, cancellationToken);
            using var query = new HttpRequestMessage(HttpMethod.Post, Host() + "query")
            {
                Content = JsonContent.Create(new { vector, topK = Math.Clamp(_options.TopK, 1, 20), includeMetadata = true, @namespace = _options.Namespace }, options: Json)
            };
            query.Headers.Add("Api-Key", _options.PineconeApiKey);
            query.Headers.Add("X-Pinecone-API-Version", _options.PineconeApiVersion);
            using var response = await _http.SendAsync(query, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Knowledge query returned {Status}", (int)response.StatusCode);
                return [];
            }
            var root = await response.Content.ReadFromJsonAsync<JsonObject>(Json, cancellationToken);
            return (root?["matches"] as JsonArray ?? [])
                .Select(ToMatch)
                .Where(m => m is not null && m.Score >= _options.MinScore && m.Text.Length > 0)
                .Select(m => m!)
                .ToList();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException && !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Knowledge search failed; answering without it");
            return [];
        }
    }

    private async Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, _embeddingBaseUrl + "/embeddings")
        {
            Content = JsonContent.Create(new { model = _options.EmbeddingModel, input = text }, options: Json)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _embeddingKey);
        using var response = await _http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var root = await response.Content.ReadFromJsonAsync<JsonObject>(Json, cancellationToken);
        return root?["data"]?[0]?["embedding"]?.Deserialize<float[]>(Json) ?? throw new JsonException("Embedding response had no vector.");
    }

    private KnowledgeMatch? ToMatch(JsonNode? match)
    {
        if (match is null) return null;
        var metadata = match["metadata"] as JsonObject;
        string Field(IEnumerable<string> names) => names.Select(n => metadata?[n] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null)
            .FirstOrDefault(s => !string.IsNullOrWhiteSpace(s))?.Trim() ?? string.Empty;
        var text = Field(_options.TextFields);
        var title = Field(_options.TitleFields);
        return new KnowledgeMatch(match["id"]?.GetValue<string>() ?? string.Empty,
            title.Length > 0 ? title : (text.Length > 60 ? text[..60] + "…" : text), text,
            match["score"]?.GetValue<double>() ?? 0);
    }

    private string Host()
    {
        var host = _options.PineconeIndexHost.Trim();
        return (host.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? host : "https://" + host).TrimEnd('/') + "/";
    }
}
