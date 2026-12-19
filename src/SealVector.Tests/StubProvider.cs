namespace SealVector.Tests;

internal sealed class StubProvider : IEmbeddingProvider
{
    internal VectorSpace? Last { get; private set; }

    public Task<EmbeddingBatch> GenerateBatchAsync(VectorSpace space, IReadOnlyList<string> texts,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Last = space;
        return Task.FromResult(new EmbeddingBatch(texts.Select(t => new float[] { 1, t.Length }).ToArray(), 3));
    }
}
