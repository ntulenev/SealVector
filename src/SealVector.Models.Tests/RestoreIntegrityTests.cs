using System.Collections.Immutable;

using SealVector.Models.Collections;
using SealVector.Models.Search;

namespace SealVector.Models.Tests;

[Trait("Category", "Unit")]
public sealed class RestoreIntegrityTests
{
    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(0)]
    public void PartitionMembershipRejectsUnresolvedOrRepeatedPositions(int second)
    {
        var index = Create(IndexType.Ivf);
        Assert.Throws<InvalidDataException>(() =>
            index.RestorePartitions([new([1, 0], [0, second])]));
        Assert.Throws<InvalidDataException>(() => index.RestorePartitions([new([1, 0], [0])]));
        Assert.Equal(2, index.SearchVector([1, 0], 2).Length);
    }

    [Fact]
    public void GraphRestorationRejectsUnexpectedLevelsAndMalformedEdges()
    {
        var index = Create(IndexType.Hnsw);
        var rows = index.Snapshot();
        var vertices = new HnswIndex(index.Spec, rows).Export(rows).ToArray();
        var first = vertices[0];
        vertices[0] = new(first.Layers.Add([]));
        Assert.Throws<InvalidDataException>(() => index.RestoreGraph(vertices));
        foreach (var edges in new ImmutableArray<int>[] { [0], [1, 1], [-1], [2] })
        {
            vertices[0] = new(first.Layers.SetItem(0, edges));
            Assert.Throws<InvalidDataException>(() => index.RestoreGraph(vertices));
        }
        Assert.Equal("mun", Assert.Single(index.SearchVector([1, 0], 1)).Id);
    }

    private static VectorIndex Create(IndexType type)
    {
        var index = new VectorIndex(new(new("clubs", 2), Index: type, Clusters: 1));
        index.UpsertBatch([new("mun", "United", [1, 0]), new("lee", "Leeds", [0, 1])]);
        index.Rebuild();
        return index;
    }
}
