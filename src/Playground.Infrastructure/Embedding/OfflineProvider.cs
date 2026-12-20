using SealVector.Abstractions.Embeddings;
using SealVector.Models.Embeddings;

namespace Playground.Infrastructure.Embedding;

/// <summary>
/// Refuses uncaptured text when hosted embedding is disabled.
/// </summary>
internal sealed class OfflineProvider : IEmbeddingProvider
{
    /// <inheritdoc/>
    public Task<EmbeddingBatch> GenerateBatchAsync(VectorSpace space, IReadOnlyList<string> texts,
        CancellationToken token) =>
        throw new InvalidOperationException(
            "Choose a captured label, use local-trigrams or restart with EnableOpenAI=true.");
}
