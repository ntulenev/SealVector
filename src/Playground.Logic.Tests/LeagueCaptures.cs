using Playground.Abstractions.Fixtures;

using SealVector.Models.Embeddings;

namespace Playground.Logic.Tests;

internal sealed class LeagueCaptures : ICapturedEmbeddings
{
    public bool TryGet(VectorSpace space, string label, out ReadOnlySpan<float> vector)
    {
        vector = _coordinates;
        return space == Space && Labels.Contains(label);
    }

    public IReadOnlyList<string> Labels { get; } = ["Leeds"];

    public VectorSpace Space { get; } = new("football", 2);

    private readonly float[] _coordinates = [1, 0];
}
