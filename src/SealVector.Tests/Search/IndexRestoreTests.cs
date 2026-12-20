using SealVector.Models.Collections;
using SealVector.Models.Search;

namespace SealVector.Tests.Search;

[Trait("Category", "Unit")]
public sealed class IndexRestoreTests
{
    [Fact]
    public void GraphExportFromAnOlderRosterCannotReplaceTheCurrentGraph()
    {
        var index = CreateIndex(IndexType.Hnsw);
        var original = index.Snapshot();
        var graph = new HnswIndex(index.Spec, original).Export(original);
        index.UpsertVector(new("new", "Newcastle United", [8, 1]));
        Assert.Throws<InvalidDataException>(() => index.RestoreGraph(graph));
        Assert.Equal("new", Assert.Single(index.SearchVector([8, 1], 1)).Id);
        Assert.Equal(original.Length + 1, index.Count);
    }

    [Fact]
    public void DenseGraphCannotReplaceAGraphWithALowerDegreeLimit()
    {
        var index = CreateIndex(IndexType.Hnsw);
        var rows = index.Snapshot();
        var dense = index.Spec with { M = 5 };
        var exported = new HnswIndex(dense, rows).Export(rows);
        var limit = HnswIndex.Capacity(0, index.Spec.M);
        Assert.Contains(exported, vertex => vertex.Layers[0].Length > limit);
        Assert.Throws<InvalidDataException>(() => index.RestoreGraph(exported));
        Assert.Equal("lee", Assert.Single(index.SearchVector([2, 1], 1)).Id);
    }

    [Fact]
    public void FinerPartitionsCannotReplaceTheConfiguredPartitionCount()
    {
        var index = CreateIndex(IndexType.Ivf);
        var sizes = index.ClusterSizes();
        var rows = index.Snapshot();
        var finer = new IvfIndex(rows, index.Spec.Clusters + 1).Export(rows).ToArray();
        Assert.Throws<InvalidDataException>(() => index.RestorePartitions(finer));
        Assert.Equal(sizes, index.ClusterSizes());
        Assert.Equal("mun", Assert.Single(index.SearchVector([1, 1], 1)).Id);
    }

    [Fact]
    public void PartitionsFromAnotherVectorWidthCannotReplaceMatchingRosterIds()
    {
        var index = CreateIndex(IndexType.Ivf);
        var sizes = index.ClusterSizes();
        var projected = index.Snapshot().Select(row => new VectorRecord(row.Id, row.Text, [row.Vector[0]])).ToArray();
        var compact = new IvfIndex(projected, index.Spec.Clusters).Export(projected).ToArray();
        Assert.Throws<InvalidDataException>(() => index.RestorePartitions(compact));
        Assert.Equal(sizes, index.ClusterSizes());
        Assert.Equal("ars", Assert.Single(index.SearchVector([3, 1], 1)).Id);
    }

    private static VectorIndex CreateIndex(IndexType type)
    {
        var index = new VectorIndex(new(new("football", 2), DistanceMetric.Euclidean, type, Clusters: 2, M: 2));
        index.UpsertBatch([
            new("mun", "Manchester United", [1, 1]),
            new("lee", "Leeds United", [2, 1]),
            new("ars", "Arsenal", [3, 1]),
            new("che", "Chelsea", [4, 1]),
            new("liv", "Liverpool", [5, 1]),
            new("mci", "Manchester City", [6, 1])
        ]);
        index.Rebuild();
        return index;
    }
}
