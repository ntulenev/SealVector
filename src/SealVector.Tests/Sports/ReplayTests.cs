using System.Collections.Immutable;

using Sports;

namespace SealVector.Tests;

public sealed class ReplayTests : IDisposable
{
    [Fact]
    public async Task TranslationsRetainTheOriginalTeamOrderAsync()
    {
        var store = SportsStoreFactory.Create(_folder.FullName, _folder.FullName);
        var file = Path.Combine(_folder.FullName, "translations.json");
        await File.WriteAllTextAsync(file, """["Manchester","Leeds"]""");
        Assert.Equal(["Manchester", "Leeds"], await store.LoadTranslationsAsync(default));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("""{"space":{"model":"football","dimensions":2}}""")]
    [InlineData("""{"space":{"model":"football","dimensions":2},"labels":["United"]}""")]
    public async Task IncompleteOverridesCannotFallBackToDifferentReplaysAsync(string json)
    {
        var store = SportsStoreFactory.Create(_folder.FullName, _folder.FullName);
        await File.WriteAllTextAsync(Path.Join(_folder.FullName, "football-2.json"), json);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            store.ReadAsync(Space, ["United"], default, default));
    }

    [Fact]
    public async Task InvalidDatasetAndModelNamesFailBeforeWritingAsync()
    {
        var store = SportsStoreFactory.Create(_folder.FullName, _folder.FullName);
        await File.WriteAllTextAsync(Path.Join(_folder.FullName, "corpus.json"), "null");
        await Assert.ThrowsAsync<InvalidDataException>(() => store.LoadCorpusAsync(default));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            store.SaveAsync(new("clubs/league", 2), ["United"], new([[1, 0]], 1), default, default));
        Assert.Equal("corpus.json", Assert.Single(_folder.GetFiles()).Name);
    }

    [Fact]
    public async Task CachedBatchRequiresTheSameLabelOrderAndShapeAsync()
    {
        var store = SportsStoreFactory.Create(_folder.FullName, _folder.FullName);
        string[] labels = ["United", "City"];
        var original = new EmbeddingBatch([[1, 0], [0, 1]], 3);
        await store.SaveAsync(Space, labels, original, default, default);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            store.ReadAsync(Space, ["City", "United"], default, default));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            store.SaveAsync(Space, labels, new([[1, 0]], 1), default, default));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            store.SaveAsync(Space, labels, new([[1, 0], [float.NaN, 0]], 1), default, default));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            store.SaveAsync(Space, labels, original, default, new CancellationToken(true)));
        var batch = await store.ReadAsync(Space, labels, default, default);
        Assert.Equal(3, batch.InputTokens);
        Assert.Equal(original.Vectors[1], batch.Vectors[1]);
    }

    [Fact]
    public async Task AdditionalReplayRequiresMatchingModelAndTranslationCountAsync()
    {
        var store = SportsStoreFactory.Create(_folder.FullName, _folder.FullName);
        string[] labels = ["United | senior"];
        await store.SaveAsync(Space, labels, new([[1, 0], [0, 1]], 3), new TranslationCount(1), default);
        var batch = await store.ReadAsync(Space, labels, new TranslationCount(1), default);
        Assert.Equal(2, batch.Vectors.Length);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            store.ReadAsync(Space, labels, new TranslationCount(2), default));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            store.ReadAsync(new("other", 2), labels, new TranslationCount(1), default));
    }

    [Theory]
    [InlineData("mun", "mun")]
    [InlineData("mun-u21", null)]
    [InlineData("MUN", null)]
    [InlineData(null, null)]
    public void ReviewAcceptsOnlyAnExactShortlistedId(string? proposal, string? expected)
    {
        Hit[] compatible = [new("mun", "Manchester United", ImmutableDictionary<string, string>.Empty, 0.9)];
        Assert.Equal(expected, Review.AcceptedId(compatible, new ReviewAnswer(proposal, new(1, 1)))?.Value);
    }

    public void Dispose() => _folder.Delete(recursive: true);

    private static readonly VectorSpace Space = new("football", 2);
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();
}
