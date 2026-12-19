namespace SealVector.Tests;

public sealed class HnswTests
{
    [Fact]
    public void PromotionLimitPreservesTheNextPlayersLevelAcrossRestoration()
    {
        // At degree two this .NET seed produces 35 consecutive promotions after 556 players.
        const int STREAK_SEED = 10999232;
        const int PLAYERS_BEFORE_STREAK = 556;
        const int V1_MAX_LEVEL = 32;
        var spec = new CollectionSpec(new("players", 2), DistanceMetric.Euclidean, IndexType.Hnsw, M: 2);
        var roster = Enumerable.Range(0, PLAYERS_BEFORE_STREAK + 1)
            .Select(i => new VectorRecord($"player-{i}", $"Player {i}", [i, 1])).ToList();
        var graph = new HnswIndex(spec, roster, STREAK_SEED);
        var exported = graph.Export(roster);
        Assert.Equal(V1_MAX_LEVEL, exported[^1].Layers.Length - 1);
        var restored = new HnswIndex(spec, roster, exported, STREAK_SEED);
        var signing = new VectorRecord("new", "New signing", [roster.Count, 1]);
        graph.Insert(signing);
        restored.Insert(signing);
        roster.Add(signing);
        var original = graph.Export(roster)[^1];
        var reopened = restored.Export(roster)[^1];
        Assert.Equal(3, original.Layers.Length - 1);
        Assert.Equal(original.Layers.Length, reopened.Layers.Length);
        for (var layer = 0; layer < original.Layers.Length; layer++)
        {
            Assert.Equal(original.Layers[layer].ToArray(), reopened.Layers[layer].ToArray());
        }
    }

    [Fact]
    public void ReplacingTheOnlyClubLeavesANavigableGraph()
    {
        var index = new VectorIndex(new(new("football", 2), Index: IndexType.Hnsw));
        index.UpsertVector(new("mun", "Man Utd", [1, 0]));
        index.Rebuild();
        index.UpsertVector(new("mun", "Manchester United", [0, 1]));
        index.UpsertVector(new("lee", "Leeds United", [1, 0]));
        var nearest = Assert.Single(index.SearchVector([0, 1], 1, efSearch: 1));
        Assert.Equal("Manchester United", nearest.Text);
        Assert.Equal(["lee", "mun"], index.SearchVector([1, 0], 2, efSearch: 1).Select(hit => hit.Id));
        Assert.Throws<ArgumentOutOfRangeException>(() => index.SearchVector([1, 0], 1, efSearch: 0));
    }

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
