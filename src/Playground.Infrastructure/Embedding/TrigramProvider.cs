using SealVector.Abstractions.Embeddings;
using SealVector.Models.Embeddings;

namespace Playground.Infrastructure.Embedding;

/// <summary>
/// Builds a local character histogram for offline labels.
/// </summary>
internal sealed class TrigramProvider : IEmbeddingProvider
{
    /// <inheritdoc/>
    public Task<EmbeddingBatch> GenerateBatchAsync(VectorSpace space, IReadOnlyList<string> texts,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(space);
        ArgumentNullException.ThrowIfNull(texts);
        var vectors = new float[texts.Count][];
        for (var i = 0; i < texts.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            vectors[i] = Encode(texts[i], space.Dimensions);
        }
        return Task.FromResult(new EmbeddingBatch(vectors, 0) { Source = EmbeddingSource.Local });
    }

    private static float[] Encode(string text, int width)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        const int RADIX = 257;
        const int GRAM = 3;
        var source = $" {text.Trim().ToLowerInvariant()} ";
        var vector = new float[width];
        for (var i = 0; i <= source.Length - GRAM; i++)
        {
            var hash = 0;
            for (var j = 0; j < GRAM; j++)
            {
                hash = (hash * RADIX + source[i + j]) % width;
            }
            vector[hash]++;
        }
        return vector;
    }

    /// <summary>
    /// Names the local character trigram vector space.
    /// </summary>
    internal const string MODEL = "local-trigrams";
}
