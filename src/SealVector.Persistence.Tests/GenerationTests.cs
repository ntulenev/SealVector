using System.IO.Abstractions.TestingHelpers;

using SealVector.Abstractions.Snapshots;
using SealVector.Models.Collections;
using SealVector.Models.Search;
using SealVector.Persistence.Snapshots;

namespace SealVector.Persistence.Tests;

[Trait("Category", "Unit")]
public sealed class GenerationTests
{
    [Theory]
    [InlineData(IndexType.Flat)]
    [InlineData(IndexType.Ivf)]
    [InlineData(IndexType.Hnsw)]
    public void ReplacingAGenerationKeepsOnlyCommittedRecordsVisible(IndexType type)
    {
        var store = new FileSnapshotStore(Root, _files);
        var teams = new VectorIndex(new(new("sports", 2), Index: type));
        store.Save(_name, teams);
        Assert.Empty(store.Load(_name).Snapshot());
        teams.UpsertVector(new("mun", "United", [1, 0]));
        store.Save(_name, teams);
        teams.Delete(new("mun"));
        var loaded = store.Load(_name);
        Assert.Equal("mun", Assert.Single(loaded.SearchVector([1, 0], 1)).Id);
        Assert.Equal(teams.Spec, loaded.Spec);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("truncated")]
    [InlineData("stale")]
    public void LosingAnOptionalGraphDoesNotLoseRecords(string damage)
    {
        var store = SaveTeam();
        var path = Find("index.bin");
        if (damage == "missing")
        {
            _files.File.Delete(path);
        }
        else
        {
            var bytes = _files.File.ReadAllBytes(path);
            _files.File.WriteAllBytes(path, damage == "truncated" ? bytes[..16] : new byte[bytes.Length]);
        }
        Assert.Equal("mun", Assert.Single(store.Load(_name).SearchVector([1, 0], 1)).Id);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(12)]
    [InlineData(16)]
    public void CorruptHeaderOrTruncatedPayloadIsRejected(int offset)
    {
        var store = SaveTeam();
        var path = Find("vectors.bin");
        var bytes = _files.File.ReadAllBytes(path);
        bytes[offset] ^= 1;
        _files.File.WriteAllBytes(path, offset == 16 ? bytes[..offset] : bytes);
        Assert.Throws<InvalidDataException>(() => store.Load(_name));
    }

    [Fact]
    public void RejectsTrailingDataAndInvalidManifest()
    {
        var store = SaveTeam();
        _files.File.AppendAllText(Find("metadata.jsonl"), "{}");
        Assert.Throws<InvalidDataException>(() => store.Load(_name));
        _files.File.WriteAllText(Find("collection.json"), "{");
        Assert.Throws<InvalidDataException>(() => store.Load(_name));
    }

    private ISnapshotStore SaveTeam()
    {
        var store = new FileSnapshotStore(Root, _files);
        var teams = new VectorIndex(new(new("sports", 2), Index: IndexType.Hnsw));
        teams.UpsertVector(new("mun", "United", [1, 0]));
        store.Save(_name, teams);
        return store;
    }

    private string Find(string file) => _files.Directory.GetFiles(Root, file, SearchOption.AllDirectories).Single();

    private static readonly string Root = Path.GetFullPath("clubs");
    private readonly MockFileSystem _files = new();
    private readonly CollectionName _name = new("teams");
}
