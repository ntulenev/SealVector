using Playground.Abstractions.Fixtures;

using SealVector.Models.Embeddings;

namespace Playground.Abstractions.Tests;

[Trait("Category", "Unit")]
public sealed class CapturedEmbeddingTests : ICapturedEmbeddings
{
    [Fact]
    public void SeedUsesTheCapturedSpaceAndRejectsMissingClubs()
    {
        ICapturedEmbeddings replay = this;
        Assert.Equal([1f, 0f], replay.Require("York City").ToArray());
        Assert.False(replay.TryGet(new VectorSpace("players", 2), "York City", out _));
        Assert.Throws<InvalidDataException>(() => replay.Require("Hull City"));
    }

    public IReadOnlyList<string> Labels { get; } = ["York City"];

    public VectorSpace Space { get; } = new("football", 2);

    public bool TryGet(VectorSpace space, string label, out ReadOnlySpan<float> vector)
    {
        vector = space == Space && Labels.Contains(label) ? [1f, 0f] : [];
        return !vector.IsEmpty;
    }
}
