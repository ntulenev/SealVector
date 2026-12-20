using Playground.Infrastructure.Fixtures;

using SealVector.Models.Embeddings;

namespace SealVector.Tests.Playground;

internal sealed class EmptyCaptures : ICapturedEmbeddings
{
    public IReadOnlyList<string> Labels => [];

    public VectorSpace Space { get; } = new("football", 2);

    public bool TryGet(VectorSpace space, string label, out ReadOnlySpan<float> vector)
    {
        vector = [];
        return false;
    }
}
