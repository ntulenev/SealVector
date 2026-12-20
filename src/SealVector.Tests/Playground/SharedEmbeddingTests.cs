using Playground.Infrastructure.Embedding;

using SealVector.Abstractions.Embeddings;
using SealVector.Models.Embeddings;

namespace SealVector.Tests.Playground;

[Trait("Category", "Unit")]
public sealed class SharedEmbeddingTests : IEmbeddingProvider
{
    [Fact]
    public async Task OverlappingRequestsOnlySubmitNewLabelsAsync()
    {
        using var cache = new CachedEmbeddings(this);
        const int TIMEOUT_SECONDS = 10;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(TIMEOUT_SECONDS));
        var first = cache.GenerateBatchAsync(_space, ["York", "Leeds"], timeout.Token);
        var second = cache.GenerateBatchAsync(_space, ["Leeds", "Hull", "Leeds"], timeout.Token);
        var third = cache.GenerateBatchAsync(_space, ["Hull"], timeout.Token);
        Assert.Equal(2, _requests.Count);
        Assert.Equal(["Hull"], _requests[1].Labels);
        _requests[1].Reply.SetResult(new([[1, 0]], 2) { Source = EmbeddingSource.OpenAI });
        var shared = await third;
        Assert.Equal(0, shared.InputTokens);
        Assert.Equal(EmbeddingSource.OpenAI, shared.Source);
        Assert.False(shared.CacheHit);
        shared.Vectors[0][0] = 9;
        var hit = await cache.GenerateBatchAsync(_space, ["Hull"], timeout.Token);
        Assert.True(hit.CacheHit);
        Assert.False(first.IsCompleted);
        _requests[0].Reply.SetResult(new([[1, 1], [0, 1]], 5));
        Assert.Equal(5, (await first).InputTokens);
        var results = await second;
        Assert.Equal(2, results.InputTokens);
        Assert.Equal([0f, 1f, 0f], results.Vectors.Select(v => v[0]));
    }

    [Fact]
    public async Task CancelingTheFirstCallerDoesNotCancelAnotherCallerAsync()
    {
        using var cache = new CachedEmbeddings(this);
        using var cancellation = new CancellationTokenSource();
        var first = cache.GenerateBatchAsync(_space, ["York"], cancellation.Token);
        var second = cache.GenerateBatchAsync(_space, ["York"], default);
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        var pending = Assert.Single(_requests);
        Assert.False(pending.Token.IsCancellationRequested);
        pending.Reply.SetResult(new([[1, 1]], 2));
        var result = await second;
        Assert.Equal([1f, 1f], Assert.Single(result.Vectors));
    }

    [Fact]
    public async Task AbandonedWorkCannotOverwriteARetryAsync()
    {
        using var cache = new CachedEmbeddings(this);
        using var cancellation = new CancellationTokenSource();
        var first = cache.GenerateBatchAsync(_space, ["York"], cancellation.Token);
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        Assert.True(_requests[0].Token.IsCancellationRequested);
        var retry = cache.GenerateBatchAsync(_space, ["York"], default);
        _requests[0].Reply.SetResult(new([[0, 1]], 2));
        var shared = cache.GenerateBatchAsync(_space, ["York"], default);
        Assert.Equal(2, _requests.Count);
        _requests[1].Reply.SetResult(new([[1, 0]], 2));
        Assert.Equal(2, (await retry).InputTokens);
        var result = await shared;
        Assert.Equal([1f, 0f], Assert.Single(result.Vectors));
    }

    [Fact]
    public async Task FailedBatchIsSharedAndTheNextRequestRetriesAsync()
    {
        using var cache = new CachedEmbeddings(this);
        var first = cache.GenerateBatchAsync(_space, ["York"], default);
        var second = cache.GenerateBatchAsync(_space, ["York"], default);
        _requests[0].Reply.SetResult(new([[1]], 2));
        await Assert.ThrowsAsync<InvalidDataException>(() => first);
        await Assert.ThrowsAsync<InvalidDataException>(() => second);
        var retry = cache.GenerateBatchAsync(_space, ["York"], default);
        _requests[1].Reply.SetResult(new([[1, 0]], 2));
        Assert.False((await retry).CacheHit);
    }

    [Fact]
    public async Task DisposalCancelsOutstandingBatchesAndRejectsNewRequestsAsync()
    {
        using var cache = new CachedEmbeddings(this);
        var request = cache.GenerateBatchAsync(_space, ["York"], default);
        cache.Dispose();
        cache.Dispose();
        Assert.True(_requests[0].Token.IsCancellationRequested);
        _requests[0].Reply.SetResult(new([[1, 0]], 2));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            cache.GenerateBatchAsync(_space, ["York"], default));
    }

    Task<EmbeddingBatch> IEmbeddingProvider.GenerateBatchAsync(VectorSpace space, IReadOnlyList<string> texts,
        CancellationToken token)
    {
        var reply = new TaskCompletionSource<EmbeddingBatch>();
        _requests.Add((texts, reply, token));
        return reply.Task;
    }

    private readonly VectorSpace _space = new("football", 2);
    private readonly List<(IReadOnlyList<string> Labels, TaskCompletionSource<EmbeddingBatch> Reply,
        CancellationToken Token)> _requests = [];
}
