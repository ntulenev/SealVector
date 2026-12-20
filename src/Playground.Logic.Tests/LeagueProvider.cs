using SealVector.Abstractions.Embeddings;
using SealVector.Models.Embeddings;

namespace Playground.Logic.Tests;

internal sealed class LeagueProvider : IEmbeddingProvider
{
    public Task<EmbeddingBatch> GenerateBatchAsync(VectorSpace space, IReadOnlyList<string> texts,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Requests.AddRange(texts);
        return Task.FromResult(new EmbeddingBatch(texts.Select(_ => new float[] { 0, 1 }).ToArray(), texts.Count));
    }

    internal List<string> Requests { get; } = [];
}
