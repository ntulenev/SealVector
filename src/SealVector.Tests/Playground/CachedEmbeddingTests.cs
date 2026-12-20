using Playground.Infrastructure.Embedding;

using SealVector.Abstractions.Embeddings;
using SealVector.Models.Embeddings;
using SealVector.Tests.Embeddings;

namespace SealVector.Tests.Playground;

[Trait("Category", "Unit")]
public sealed class CachedEmbeddingTests
{
    [Fact]
    public async Task ReusesOnlyExactLabelsInTheSameSpaceAndReturnsOwnedBuffersAsync()
    {
        var provider = new StubProvider();
        using var cache = new CachedEmbeddings(provider);
        var space = new VectorSpace("football", 2);
        var first = await cache.GenerateBatchAsync(space, ["Leeds", "Leeds", "LEEDS"], default);
        Assert.Equal(["Leeds", "LEEDS"], provider.Inputs);
        first.Vectors[0][0] = 9;
        Assert.Equal(1, first.Vectors[1][0]);
        var repeat = await cache.GenerateBatchAsync(new VectorSpace("football", 2), ["Leeds"], default);
        Assert.Equal(0, repeat.InputTokens);
        Assert.Equal(1, repeat.Vectors[0][0]);
        var mixed = await cache.GenerateBatchAsync(space, ["York", "Leeds"], default);
        Assert.Equal(["York"], provider.Inputs);
        Assert.Equal(5, mixed.Vectors[1][1]);
        var football = await ((IEmbeddingProvider)cache).GenerateAsync(new VectorSpace("football", 3),
            "Leeds", default);
        Assert.Equal(3, football.InputTokens);
        var rugby = await ((IEmbeddingProvider)cache).GenerateAsync(new VectorSpace("rugby", 2),
            "Leeds", default);
        Assert.Equal(3, rugby.InputTokens);
    }

    [Fact]
    public async Task ProviderBufferReuseCannotChangeAnEarlierCacheEntryAsync()
    {
        float[] buffer = [1, 0];
        var provider = new StubProvider { Response = new EmbeddingBatch([buffer], 1) };
        using var cache = new CachedEmbeddings(provider);
        var space = new VectorSpace("football", 2);
        await cache.GenerateBatchAsync(space, ["Leeds"], default);

        buffer[0] = 0;
        buffer[1] = 1;
        var mixed = await cache.GenerateBatchAsync(space, ["Manchester", "Leeds"], default);
        Assert.Equal(["Manchester"], provider.Inputs);
        Assert.Equal([0f, 1f], mixed.Vectors[0]);
        Assert.Equal([1f, 0f], mixed.Vectors[1]);

        var repeat = await cache.GenerateBatchAsync(space, ["Leeds"], default);
        Assert.True(repeat.CacheHit);
        Assert.Equal([1f, 0f], repeat.Vectors[0]);
    }

    [Fact]
    public async Task LargeImportsSurviveEvictionAndSkipLongLabelsAsync()
    {
        using var cache = new CachedEmbeddings(new StubProvider());
        var space = new VectorSpace("football", 2);
        var players = Enumerable.Range(1, 257).Select(i => $"Player {i}").ToArray();
        var result = await cache.GenerateBatchAsync(space, players, default);
        Assert.Equal(players.Length, result.Vectors.Length);
        Assert.Equal(0, (await ((IEmbeddingProvider)cache).GenerateAsync(space, players[^1], default)).InputTokens);
        Assert.Equal(3, (await ((IEmbeddingProvider)cache).GenerateAsync(space, players[0], default)).InputTokens);
        var longName = new string('A', 513);
        await ((IEmbeddingProvider)cache).GenerateAsync(space, longName, default);
        Assert.Equal(3, (await ((IEmbeddingProvider)cache).GenerateAsync(space, longName, default)).InputTokens);
    }
}
