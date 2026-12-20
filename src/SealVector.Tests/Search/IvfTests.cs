using SealVector.Collections;
using SealVector.Models.Collections;
using SealVector.Models.Search;

namespace SealVector.Tests.Search;

[Trait("Category", "Unit")]
public sealed class IvfTests
{
    [Fact]
    public void EmptyPartitionsDoNotConsumeTheProbeBudget()
    {
        var index = new VectorIndex(new(new("football", 1), DistanceMetric.Euclidean, IndexType.Ivf, 3));
        index.UpsertBatch([new("mun", "Manchester United", [0]), new("lee", "Leeds United", [0]),
            new("ars", "Arsenal", [10])]);
        Assert.Equal([2, 0, 1], index.ClusterSizes());
        Assert.Equal(["lee", "mun"], index.SearchVector([0], 3, probes: 1).Select(hit => hit.Id));
        Assert.Equal(["lee", "mun", "ars"], index.SearchVector([0], 3, probes: 2).Select(hit => hit.Id));
    }

    [Fact]
    public void MissingNeighborAtClusterBoundaryReturnsWithSecondProbe()
    {
        var spec = new CollectionSpec(new("line", 1), DistanceMetric.Euclidean, IndexType.Ivf, 2, 1);
        var teams = new VectorCollection(spec);
        teams.UpsertBatch([new("a", "United", [0]), new("b", "Leeds", [4]),
            new("c", "City", [6]), new("d", "Arsenal", [10])]);
        Assert.Equal([2, 2], teams.ClusterSizes());
        Assert.Equal(["b", "a"], teams.SearchVector([4.9f], 2).Select(h => h.Id));
        Assert.Equal(["b", "c"], teams.SearchVector([4.9f], 2, probes: 2).Select(h => h.Id));
        teams.Delete("b");
        teams.UpsertVector(new("d", "Arsenal", [4.8f]));
        Assert.Equal("d", teams.SearchVector([4.9f], 1, probes: 2).Single().Id);
        Assert.Equal(3, teams.ClusterSizes().Sum());
    }
}
