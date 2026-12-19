using System.Net.Http.Headers;
using System.Net.Http.Json;

using Microsoft.Extensions.Options;

namespace SealVector.Embeddings;

/// <summary>Submits float embedding requests to the OpenAI API.</summary>
public sealed class OpenAiProvider : IEmbeddingProvider
{
    /// <summary>Uses the supplied HTTP transport and host-bound credentials.</summary>
    /// <param name="clients">Transport factory.</param>
    /// <param name="settings">Validated provider settings.</param>
    /// <param name="decoder">Protocol decoder.</param>
    public OpenAiProvider(IHttpClientFactory clients, IOptions<OpenAiOptions> settings, IEmbeddingDecoder decoder)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(clients);
        ArgumentNullException.ThrowIfNull(decoder);
        _clients = clients;
        _decoder = decoder;
        _key = settings.Value.ApiKey;
    }

    /// <inheritdoc/>
    public async Task<EmbeddingBatch> GenerateBatchAsync(VectorSpace space, IReadOnlyList<string> texts,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(space);
        if (!OpenAiOptions.Supports(space) || texts.Count == 0 || texts.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("Expected a supported vector space and non-empty labels.");
        }
        if (string.IsNullOrWhiteSpace(_key))
        {
            throw new InvalidOperationException("Set OPENAI_API_KEY to enable hosted embeddings.");
        }
        using var client = _clients.CreateClient(nameof(OpenAiProvider));
        using var request = new HttpRequestMessage(HttpMethod.Post, ENDPOINT)
        {
            Content = JsonContent.Create(new
            {
                model = space.Model,
                dimensions = space.Dimensions,
                input = texts,
                encoding_format = FORMAT
            })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue(SCHEME, _key);
        using var response = await client.SendAsync(request, token);
        response.EnsureSuccessStatusCode();
        return await _decoder.DecodeAsync(response.Content, texts.Count, space.Dimensions, token);
    }

    private const string ENDPOINT = "https://api.openai.com/v1/embeddings";
    private const string SCHEME = "Bearer";
    private const string FORMAT = "float";
    private readonly string? _key;
    private readonly IHttpClientFactory _clients;
    private readonly IEmbeddingDecoder _decoder;
}
