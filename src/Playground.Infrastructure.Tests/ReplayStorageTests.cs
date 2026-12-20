using System.IO.Abstractions.TestingHelpers;
using System.IO.Compression;
using System.Text.Json;

using Playground.Abstractions.Experiments;
using Playground.Infrastructure.Storage;
using Playground.Models.Experiments;

using SealVector.Models.Embeddings;

namespace Playground.Infrastructure.Tests;

[Trait("Category", "Unit")]
public sealed class ReplayStorageTests
{
    [Fact]
    public async Task OriginalFixtureIsReplacedOnlyWithAnAlignedBatchAsync()
    {
        var store = Create();
        var path = Path.Combine(Root, "replay");
        _files.Directory.CreateDirectory(path);
        await using (var stream = new GZipStream(_files.File.Create(Path.Combine(path, "clubs-2.json.gz")),
            CompressionMode.Compress))
        {
            await JsonSerializer.SerializeAsync(stream, new Replay(Space, ["United"], new([[1, 0]], 4)));
        }
        string[] labels = ["United"];
        Assert.Equal(4, (await store.ReadAsync(Space, labels, default, default)).InputTokens);
        await store.SaveAsync(Space, labels, new([[0, 1]], 3), default, default);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            store.SaveAsync(Space, labels, new([[1]], 2), default, default));
        Assert.Equal(3, (await store.ReadAsync(Space, labels, default, default)).InputTokens);
        await Assert.ThrowsAsync<InvalidDataException>(() => store.ReadAsync(Space, ["City"], default, default));
        var json = _files.File.ReadAllText(Path.Combine(Root, "clubs-2.json"));
        Assert.DoesNotContain("source", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task TranslationCountsAndLabelsMustMatchTheSelectedSpaceAsync()
    {
        var store = Create();
        var extra = new TranslationCount(1);
        await store.SaveAsync(Space, ["United"], new([[1, 0], [0, 1]], 2), extra, default);
        Assert.Equal(2, (await store.ReadAsync(Space, ["United"], extra, default)).Vectors.Length);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            store.ReadAsync(Space, ["United"], new(2), default));
        await Assert.ThrowsAsync<ArgumentException>(() => store.ReadAsync(new("clubs/league", 2), [], extra, default));
        _files.File.WriteAllText(Path.Combine(Root, "translations.json"), """["United"]""");
        Assert.Equal("United", Assert.Single(await store.LoadTranslationsAsync(default)));
        _files.File.WriteAllText(Path.Combine(Root, "corpus.json"), "null");
        await Assert.ThrowsAsync<InvalidDataException>(() => store.LoadCorpusAsync(default));
    }

    [Fact]
    public async Task CorpusReaderResolvesAPlayerAndKeepsTheAnswerKeyOutOfEmbeddingLabelsAsync()
    {
        var store = Create();
        _files.File.WriteAllText(Path.Combine(Root, "corpus.json"), """
            {
              "teams": [{"id":"lee","text":"Leeds United","metadata":{
                "sport":"Football","country":"England","gender":"Men","age":"Senior"}}],
              "championships": [],
              "players": [{"id":"p1","text":"Sam","metadata":{"team":"Leeds United","position":"Forward"}}],
              "queries": [{"text":"Leeds Utd","expected":"lee","metadata":{}}]
            }
            """);

        var corpus = await store.LoadCorpusAsync(default);
        Assert.Equal(["Leeds United", "Sam", "Leeds Utd"], corpus.Labels());
    }

    [Fact]
    public async Task NullCachedReplayIsRejectedInsteadOfFallingBackToAnotherSpaceAsync()
    {
        var store = Create();
        _files.File.WriteAllText(Path.Combine(Root, "clubs-2.json"), "null");
        await Assert.ThrowsAsync<InvalidDataException>(() => store.ReadAsync(Space, ["United"], default, default));
    }

    private ISportsStore Create()
    {
        _files.Directory.CreateDirectory(Root);
        return SportsStoreFactory.Replay(Root, _files);
    }

    private static readonly string Root = Path.GetFullPath("sports");
    private static readonly VectorSpace Space = new("clubs", 2);
    private readonly MockFileSystem _files = new();
}
