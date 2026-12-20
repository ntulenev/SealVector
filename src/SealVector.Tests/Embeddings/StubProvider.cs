using SealVector.Abstractions.Embeddings;
using SealVector.Models.Embeddings;

namespace SealVector.Tests.Embeddings;

internal sealed class StubProvider : IEmbeddingProvider
{
    internal VectorSpace? Last { get; private set; }

    internal string[] Inputs { get; private set; } = [];

    internal EmbeddingBatch? Response { get; init; }

    public Task<EmbeddingBatch> GenerateBatchAsync(VectorSpace space, IReadOnlyList<string> texts,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Last = space;
        Inputs = texts.ToArray();
        var vectors = texts.Select(t =>
        {
            var vector = new float[space.Dimensions];
            vector[0] = 1;
            vector[^1] = t.Length;
            return vector;
        }).ToArray();
        return Task.FromResult(Response ?? new EmbeddingBatch(vectors, 3));
    }
}
