using System.Net.Http.Headers;
using System.Net.Http.Json;

using Microsoft.Extensions.Options;

using SealVector.Abstractions.Embeddings;
using SealVector.Embeddings.Protocol;
using SealVector.Models.Embeddings;

namespace SealVector.Embeddings;

/// <summary>
/// Submits float embedding requests to the OpenAI API.
/// </summary>
public sealed class OpenAiProvider : IEmbeddingProvider
{
    /// <summary>
    /// Uses the supplied HTTP transport and host-bound credentials.
    /// </summary>
    /// <param name="clients">
    /// Transport factory.
    /// </param>
    /// <param name="settings">
    /// Validated provider settings.
    /// </param>
    /// <param name="decoder">
    /// Protocol decoder.
    /// </param>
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
        var payload = new EmbeddingRequest(space, texts);
        if (string.IsNullOrWhiteSpace(_key))
        {
            throw new InvalidOperationException("Set OPENAI_API_KEY to enable hosted embeddings.");
        }
        using var client = _clients.CreateClient(nameof(OpenAiProvider));
        using var request = new HttpRequestMessage(HttpMethod.Post, ENDPOINT)
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue(SCHEME, _key);
        using var response = await client.SendAsync(request, token);
        response.EnsureSuccessStatusCode();
        return await _decoder.DecodeAsync(response.Content, payload.Input.Length, payload.Dimensions, token);
    }

    private const string ENDPOINT = "https://api.openai.com/v1/embeddings";
    private const string SCHEME = "Bearer";
    private readonly string? _key;
    private readonly IHttpClientFactory _clients;
    private readonly IEmbeddingDecoder _decoder;
}
