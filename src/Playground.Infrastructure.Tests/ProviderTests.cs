using Playground.Infrastructure.Embedding;

using SealVector.Models.Embeddings;

namespace Playground.Infrastructure.Tests;

[Trait("Category", "Unit")]
public sealed class ProviderTests
{
    [Fact]
    public async Task OfflineRoutingDistinguishesLocalCapturedAndUnsupportedInputsAsync()
    {
        var captures = ProviderFactory.Fixtures();
        var provider = ProviderFactory.Router(captures);
        var directory = ProviderFactory.Directory(captures, false);
        Assert.Contains("Man Utd", directory.Labels);
        Assert.Equal(new EmbeddingAvailability(false, true), directory.Describe(captures.Space));
        Assert.True(ProviderFactory.Directory(captures, true).Describe(captures.Space).Live);
        var local = new VectorSpace(TrigramProvider.MODEL, 17);
        Assert.False(ProviderFactory.Directory(captures, true).Describe(local).Live);
        var grams = await provider.GenerateBatchAsync(local, [" Leeds ", "LEEDS", "A"], default);
        Assert.Equal(grams.Vectors[0], grams.Vectors[1]);
        Assert.Equal(1, grams.Vectors[2].Sum());
        var replay = await provider.GenerateAsync(captures.Space, "Bayern München", default);
        Assert.Equal(EmbeddingSource.Local, grams.Source);
        Assert.Equal(EmbeddingSource.Replay, replay.Source);
        Assert.Contains("Bayern München", directory.Labels);
        Assert.Equal(0, replay.InputTokens);
        Assert.False(captures.TryGet(local, "Man Utd", out _));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            provider.GenerateAsync(captures.Space, "Unknown club", default));
        await Assert.ThrowsAsync<ArgumentException>(() => provider.GenerateBatchAsync(local, [], default));
        await Assert.ThrowsAsync<ArgumentException>(() => provider.GenerateAsync(local, " ", default));
    }
}
