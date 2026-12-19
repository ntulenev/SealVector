namespace SealVector.Tests;

public sealed class HnswTests
{
    [Fact]
    public void SearchesAfterInsertsReplacementsTombstonesAndRebuild()
    {
        var index = new VectorCollection(new(new("sports", 2), DistanceMetric.Euclidean,
            IndexType.Hnsw, M: 6, EfConstruction: 24, EfSearch: 32));
        Assert.Empty(index.SearchVector([0, 0], 5));
        for (var i = 0; i < 80; i++)
        {
            index.UpsertVector(new($"club-{i}", "Club", [i, 1]));
        }
        Assert.Equal("club-51", index.SearchVector([51, 1], 1).Single().Id);
        index.Delete("club-51");
        index.UpsertVector(new("club-52", "United", [500, 1]));
        index.UpsertVector(new("cup", "Cup", [51, 1]));
        for (var pass = 0; pass < 2; pass++)
        {
            var hits = index.SearchVector([51, 1], 5);
            Assert.Equal("cup", hits[0].Id);
            Assert.DoesNotContain(hits, x => x.Id is "club-51" or "club-52");
            Assert.Equal(5, hits.Select(h => h.Id).Distinct().Count());
            index.Rebuild();
        }
    }
}
