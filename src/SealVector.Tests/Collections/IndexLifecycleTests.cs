using SealVector.Models.Collections;
using SealVector.Models.Search;

namespace SealVector.Tests.Collections;

[Trait("Category", "Unit")]
public sealed class IndexLifecycleTests
{
    [Fact]
    public void BudgetAppliesToOneCompleteSnapshot()
    {
        var index = new VectorIndex(new(new("clubs", 2)));
        Assert.Empty(index.Snapshot(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => index.Snapshot(-1));
        index.UpsertVector(new("mun", "Manchester United", [1, 0]));
        var saved = index.Snapshot(1);
        index.UpsertVector(new("lee", "Leeds United", [0, 1]));
        Assert.Throws<ArgumentException>(() => index.Snapshot(1));
        Assert.Equal("mun", Assert.Single(saved).Id);
        Assert.Equal(index.Snapshot().AsEnumerable(), index.Snapshot(2));
    }

    [Fact]
    public void FirstGraphBuildSkipsDeletedClubs()
    {
        var index = new VectorIndex(new(new("clubs", 2), Index: IndexType.Hnsw));
        index.UpsertBatch([new("mun", "Manchester United", [1, 0]), new("lee", "Leeds United", [0, 1])]);
        Assert.True(index.Delete(new("mun")));
        Assert.Equal("lee", Assert.Single(index.SearchVector([1, 0], 2)).Id);
    }

    [Theory]
    [InlineData(IndexType.Flat)]
    [InlineData(IndexType.Ivf)]
    [InlineData(IndexType.Hnsw)]
    public async Task RankingCannotMixRosterRevisionsAsync(IndexType type)
    {
        var index = new VectorIndex(new(new("clubs", 2), Index: type));
        static VectorRecord[] Roster(string season)
        {
            return [new("mun", season, [1, 0]), new("lee", season, [0, 1])];
        }

        index.UpsertBatch(Roster("2025"));
        index.Rebuild();
        var writer = Task.Run(() =>
        {
            for (var year = 2026; year <= 2050; year++)
            {
                index.UpsertBatch(Roster(year.ToString()));
            }
        });
        for (var search = 0; search < 50; search++)
        {
            var results = index.SearchVector([1, 0], 2);
            Assert.Equal(2, results.Length);
            Assert.Equal(results[0].Text, results[1].Text);
        }
        await writer;
        Assert.All(index.SearchVector([1, 0], 2), hit => Assert.Equal("2050", hit.Text));
        Assert.True(index.Delete(new("mun")));
        Assert.Equal("lee", Assert.Single(index.SearchVector([1, 0], 2)).Id);
    }
}
