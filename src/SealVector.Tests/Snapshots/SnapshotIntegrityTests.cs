using System.Text.Json.Nodes;

using SealVector.Abstractions.Snapshots;
using SealVector.Models.Collections;
using SealVector.Models.Search;
using SealVector.Persistence.Snapshots;

namespace SealVector.Tests.Snapshots;

[Trait("Category", "Integration")]
public sealed class SnapshotIntegrityTests : IDisposable
{
    [Theory]
    [InlineData("Version", "2")]
    [InlineData("Count", "-1")]
    [InlineData("Generation", "null")]
    [InlineData("Generation", "\"00000000-0000-0000-0000-000000000000\"")]
    [InlineData("Spec", "null")]
    [InlineData("Space", "null")]
    [InlineData("Metric", "99")]
    [InlineData("root", "null")]
    public void InvalidManifestFailsBeforeReadingTheGeneration(string field, string json)
    {
        Save(IndexType.Flat);
        var path = FilePath("collection.json");
        var header = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        var target = field is "Space" or "Metric" ? header["Spec"]!.AsObject() : header;
        target[field] = JsonNode.Parse(json);
        File.WriteAllText(path, field == "root" ? json : header.ToJsonString());
        Assert.Throws<InvalidDataException>(Load);
    }

    [Theory]
    [InlineData("Position", null)]
    [InlineData("Position", "1")]
    [InlineData("Text", "null")]
    [InlineData("Id", "\" \"")]
    [InlineData("Id", "\"lee\"")]
    [InlineData("Metadata", "null")]
    [InlineData("Metadata", """{"country":null}""")]
    [InlineData("Metadata", """{" ":"England"}""")]
    [InlineData("root", "null")]
    [InlineData("extra", "{}")]
    [InlineData("missing", null)]
    public void RejectsDamagedAuthoritativeLabels(string field, string? json)
    {
        Save(IndexType.Flat);
        var path = FilePath("metadata.jsonl");
        var rows = File.ReadAllLines(path).ToList();
        var first = JsonNode.Parse(rows[0])!.AsObject();
        if (json is null)
        {
            first.Remove(field);
        }
        else
        {
            first[field] = JsonNode.Parse(json);
        }
        rows[0] = field == "root" ? "null" : first.ToJsonString();
        if (field == "extra")
        {
            rows.Add("{}");
        }
        if (field == "missing")
        {
            rows.RemoveAt(rows.Count - 1);
        }
        File.WriteAllLines(path, rows);
        Assert.Throws<InvalidDataException>(Load);
    }

    [Theory]
    [InlineData(IndexType.Flat)]
    [InlineData(IndexType.Ivf)]
    [InlineData(IndexType.Hnsw)]
    public void EmptySnapshotCanAcceptTheFirstClubAfterReload(IndexType type)
    {
        var index = new VectorIndex(new(new("football", 2), Index: type));
        Store.Save(Name, index);
        var loaded = Load();
        Assert.Empty(loaded.SearchVector([1, 0], 1));
        loaded.UpsertVector(new("mun", "Manchester United", [1, 0]));
        Assert.Equal("mun", Assert.Single(loaded.SearchVector([1, 0], 1)).Id);
    }

    [Theory]
    [InlineData(-1, 1, 1)]
    [InlineData(33, 1, 1)]
    [InlineData(1, 1, 1)]
    [InlineData(0, -1, 1)]
    [InlineData(0, 25, 1)]
    [InlineData(0, 1, 0)]
    [InlineData(0, 1, 3)]
    [InlineData(0, 2, 1)]
    [InlineData(0, 0, 1)]
    public void InvalidGraphCacheCannotHideAClub(int firstLevel, int degree, int target)
    {
        Save(IndexType.Hnsw);
        using (var writer = RewriteCache())
        {
            writer.Write(firstLevel);
            writer.Write(0);
            writer.Write(0);
            writer.Write(degree);
            for (var edge = 0; edge < degree; edge++)
            {
                writer.Write(target);
            }
            if (firstLevel == 1)
            {
                writer.Write(0);
            }
            // The other clubs point back to the entry. A bad entry can hide Arsenal.
            for (var i = 0; i < 2; i++)
            {
                writer.Write(1);
                writer.Write(0);
            }
        }
        Assert.Equal("ars", Assert.Single(Load().SearchVector([-1, 0], 1)).Id);
    }

    [Theory]
    [InlineData(float.NaN, 0, 1, 2, false)]
    [InlineData(1, 0, 0, 2, false)]
    [InlineData(1, 0, 1, 3, false)]
    [InlineData(1, 0, 1, null, false)]
    [InlineData(1, 0, 1, 2, true)]
    public void InvalidPartitionsRebuildFromAllClubs(float center, int first, int second, int? last, bool trailing)
    {
        Save(IndexType.Ivf);
        using (var writer = RewriteCache())
        {
            writer.Write(center);
            writer.Write(0f);
            writer.Write(last.HasValue ? 3 : 2);
            writer.Write(first);
            writer.Write(second);
            if (last.HasValue)
            {
                writer.Write(last.Value);
            }
            writer.Write(-1f);
            writer.Write(0f);
            writer.Write(0);
            if (trailing)
            {
                writer.Write(0);
            }
        }
        var restored = Load();
        Assert.Equal([2, 1], restored.ClusterSizes());
        Assert.Equal("ars", Assert.Single(restored.SearchVector([-1, 0], 1, probes: 1)).Id);
    }

    [Fact]
    public void UpperLayerEdgesCannotPointToBaseOnlyVertices()
    {
        Save(IndexType.Hnsw, degree: 2);
        // The v1 seed gives the third club an upper layer. The first two only have the base layer.
        using (var writer = RewriteCache())
        {
            int[] levels = [0, 0, 1];
            int[][] neighbors = [[1, 2], [0, 2], [0, 1], [1]];
            foreach (var level in levels)
            {
                writer.Write(level);
            }
            foreach (var layer in neighbors)
            {
                writer.Write(layer.Length);
                foreach (var position in layer)
                {
                    writer.Write(position);
                }
            }
        }
        Assert.Equal("lee", Assert.Single(Load().SearchVector([0, 1], 1)).Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MissingOrStaleCacheStillAllowsSearch(bool missing)
    {
        Save(IndexType.Hnsw);
        var path = FilePath("index.bin");
        if (missing)
        {
            File.Delete(path);
        }
        else
        {
            File.WriteAllBytes(path, Guid.Empty.ToByteArray());
        }
        Assert.Equal("ars", Assert.Single(Load().SearchVector([-1, 0], 1)).Id);
    }

    [Fact]
    public void MissingVectorsRemainDistinctFromCorruptData()
    {
        Save(IndexType.Flat);
        var path = FilePath("vectors.bin");
        File.WriteAllBytes(path, []);
        Assert.Throws<InvalidDataException>(Load);
        File.Delete(path);
        Assert.Throws<FileNotFoundException>(Load);
    }

    public void Dispose() => _folder.Delete(true);

    private BinaryWriter RewriteCache()
    {
        var stream = File.OpenWrite(FilePath("index.bin"));
        var generationSize = Guid.Empty.ToByteArray().Length;
        stream.SetLength(generationSize);
        stream.Position = generationSize;
        return new BinaryWriter(stream);
    }

    private void Save(IndexType type, int degree = 12)
    {
        var index = new VectorIndex(new(new("football", 2), Index: type, Clusters: 2, M: degree));
        index.UpsertBatch([new("mun", "Manchester United", [1, 0]), new("lee", "Leeds United", [0, 1]),
            new("ars", "Arsenal", [-1, 0])]);
        Store.Save(Name, index);
    }

    private string FilePath(string name) =>
        Assert.Single(_folder.GetFiles(name, SearchOption.AllDirectories)).FullName;

    private VectorIndex Load() => Store.Load(Name);

    private ISnapshotStore Store => new FileSnapshotStore(_folder.FullName);

    private static CollectionName Name => new("teams");

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();
}
