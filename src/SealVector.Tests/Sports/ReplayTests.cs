using System.Collections.Immutable;

using Sports;

namespace SealVector.Tests;

public sealed class ReplayTests : IDisposable
{
    [Theory]
    [InlineData("null")]
    [InlineData("""{"space":{"model":"football","dimensions":2}}""")]
    [InlineData("""{"space":{"model":"football","dimensions":2},"labels":["United"]}""")]
    public async Task IncompleteOverridesCannotFallBackToDifferentReplaysAsync(string json)
    {
        var store = SportsStoreFactory.Create(_folder.FullName, _folder.FullName);
        await File.WriteAllTextAsync(Path.Join(_folder.FullName, "football-2.json"), json);
        await Assert.ThrowsAsync<InvalidDataException>(() => store.ReadAsync(Space, ["United"], 0, default));
    }

    [Fact]
    public async Task InvalidDatasetAndModelNamesFailBeforeWritingAsync()
    {
        var store = SportsStoreFactory.Create(_folder.FullName, _folder.FullName);
        await File.WriteAllTextAsync(Path.Join(_folder.FullName, "corpus.json"), "null");
        await Assert.ThrowsAsync<InvalidDataException>(() => store.LoadCorpusAsync(default));
        var replay = new Replay(new("clubs/league", 2), ["United"], new([[1, 0]], 1));
        await Assert.ThrowsAsync<ArgumentException>(() => store.SaveAsync(replay, 0, default));
        Assert.Equal("corpus.json", Assert.Single(_folder.GetFiles()).Name);
    }

    [Fact]
    public async Task CachedBatchRequiresTheSameLabelOrderAndShapeAsync()
    {
        var store = SportsStoreFactory.Create(_folder.FullName, _folder.FullName);
        string[] labels = ["United", "City"];
        var replay = new Replay(Space, labels, new EmbeddingBatch([[1, 0], [0, 1]], 3));
        await store.SaveAsync(replay, 0, default);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            store.ReadAsync(Space, ["City", "United"], 0, default));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            store.SaveAsync(replay with { Batch = new([[1, 0]], 1) }, 0, default));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            store.SaveAsync(replay with { Batch = new([[1, 0], [float.NaN, 0]], 1) }, 0, default));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            store.SaveAsync(replay, 0, new CancellationToken(true)));
        var batch = await store.ReadAsync(Space, labels, 0, default);
        Assert.Equal(3, batch.InputTokens);
        Assert.Equal(replay.Batch.Vectors[1], batch.Vectors[1]);
    }

    [Fact]
    public async Task AdditionalReplayRequiresMatchingModelAndTranslationCountAsync()
    {
        var store = SportsStoreFactory.Create(_folder.FullName, _folder.FullName);
        string[] labels = ["United | senior"];
        await store.SaveAsync(new Replay(Space, labels, new([[1, 0], [0, 1]], 3)), 1, default);
        var batch = await store.ReadAsync(Space, labels, 1, default);
        Assert.Equal(2, batch.Vectors.Length);
        await Assert.ThrowsAsync<InvalidDataException>(() => store.ReadAsync(Space, labels, 2, default));
        await Assert.ThrowsAsync<InvalidDataException>(() => store.ReadAsync(new("other", 2), labels, 1, default));
    }

    [Theory]
    [InlineData("mun", "mun")]
    [InlineData("mun-u21", null)]
    [InlineData("MUN", null)]
    [InlineData(null, null)]
    public void ReviewAcceptsOnlyAnExactShortlistedId(string? proposal, string? expected)
    {
        Hit[] compatible = [new("mun", "Manchester United", ImmutableDictionary<string, string>.Empty, 0.9)];
        Assert.Equal(expected, Review.AcceptedId(compatible, new ReviewAnswer(proposal, 1, 1))?.Value);
    }

    public void Dispose() => _folder.Delete(recursive: true);

    private static readonly VectorSpace Space = new("football", 2);
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();
}
