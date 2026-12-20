using Playground.Models.Embedding;

using SealVector.Models.Embeddings;

namespace Playground.Logic.Tests;

[Trait("Category", "Unit")]
public sealed class EmbeddingTests
{
    [Fact]
    public async Task RepeatedCapturesStayLocalAndOnlyMissingLabelsConsumeTokensAsync()
    {
        var local = new LeagueProvider();
        var hosted = new LeagueProvider();
        var captures = new LeagueCaptures();
        var router = RouterFactory.Create(local, captures, hosted);
        var replay = await router.GenerateAsync(captures.Space, "Leeds", default);
        Assert.Equal(EmbeddingSource.Replay, replay.Source);
        Assert.Equal(0, replay.InputTokens);
        replay.Vectors[0][0] = 0;
        var batch = await router.GenerateBatchAsync(captures.Space, ["Leeds", "York", "Leeds"], default);
        Assert.Equal(["York"], hosted.Requests);
        Assert.Empty(local.Requests);
        Assert.Equal(1, batch.InputTokens);
        Assert.Equal([1f, 0f, 1f], batch.Vectors.Select(v => v[0]));
    }

    [Fact]
    public async Task LocalModelBypassesReplayAndARejectedBatchNeverReachesTheHostAsync()
    {
        var local = new LeagueProvider();
        var hosted = new LeagueProvider();
        var space = new VectorSpace(EmbeddingSettings.LOCAL_MODEL, 2);
        var router = RouterFactory.Create(local, new LeagueCaptures(), hosted);
        await router.GenerateAsync(space, "Leeds", default);
        await Assert.ThrowsAsync<ArgumentException>(() => router.GenerateBatchAsync(space, [], default));
        await Assert.ThrowsAsync<ArgumentException>(() => router.GenerateAsync(space, " ", default));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => router.GenerateAsync(space, "York", new(true)));
        Assert.Equal(["Leeds"], local.Requests);
        Assert.Empty(hosted.Requests);
    }
}
