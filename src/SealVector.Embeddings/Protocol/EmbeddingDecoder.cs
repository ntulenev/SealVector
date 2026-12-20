using System.Net.Http.Json;
using System.Text.Json;

using SealVector.Models.Embeddings;

namespace SealVector.Embeddings.Protocol;

/// <summary>
/// Decodes indexed float responses, rejecting malformed batches.
/// </summary>
public sealed class EmbeddingDecoder : IEmbeddingDecoder
{
    /// <inheritdoc/>
    public async Task<EmbeddingBatch> DecodeAsync(HttpContent content, int count, int dimensions,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(content);
        var batch = await content.ReadFromJsonAsync<EmbeddingResponse>(token);
        if (batch?.Data?.Length != count || batch.Usage?.PromptTokens is not int tokens || tokens < 0)
        {
            throw new InvalidDataException("Invalid embedding count or token usage.");
        }
        var result = new float[count][];
        foreach (var item in batch.Data)
        {
            if (item?.Index is not int index || index < 0 || index >= count || result[index] != null
                || item.Embedding?.Length != dimensions || item.Embedding.Any(x => !float.IsFinite(x))
                || item.Embedding.All(x => x == 0))
            {
                throw new InvalidDataException("Invalid embedding index or vector.");
            }
            result[index] = item.Embedding;
        }
        return new EmbeddingBatch(result, tokens) { Source = EmbeddingSource.OpenAI };
    }
}
