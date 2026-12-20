using SealVector.Models.Collections;
using SealVector.Models.Search;

namespace SealVector.Tests.Search;

[Trait("Category", "Unit")]
public sealed class SearchLimitsTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void SearchBudgetsRejectNonPositiveCounts(int count)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ResultLimit(count));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProbeCount(count));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SearchWidth(count));
        Assert.Throws<ArgumentException>(() => new VectorQuery("Leeds", null, 2, efSearch: count));
        Assert.Throws<ArgumentException>(() => new VectorQuery("Leeds", null, 2, probes: count));
    }

    [Fact]
    public void NumericAndTypedLimitsUseTheSamePartitionsAndRankings()
    {
        var index = new VectorIndex(new(new("football", 1), DistanceMetric.Euclidean, IndexType.Ivf, 2, 1));
        index.UpsertBatch([new("mun", "Manchester United", [1]), new("lee", "Leeds United", [9])]);
        var query = new VectorQuery(null, [1], 3, probes: 2, efSearch: 4);
        var limits = new SearchLimits(new(3), new(2), new(4));
        Assert.Equal(limits, query.GetLimits());
        Assert.Equal(2, query.Probes);
        Assert.Equal(4, query.EfSearch);
        var hits = index.Search([1], limits);
        Assert.Equal(["mun", "lee"], hits.Select(hit => hit.Id));
        Assert.Equal(index.SearchVector([1], query.TopK, probes: query.Probes, efSearch: query.EfSearch), hits);
        var defaults = new VectorQuery(null, [1], 3);
        Assert.Null(defaults.Probes);
        Assert.Null(defaults.EfSearch);
        Assert.Equal("mun", Assert.Single(index.Search([1], defaults.GetLimits())).Id);
        Assert.Throws<ArgumentNullException>(() => index.Search([1], null!));
        Assert.Throws<ArgumentNullException>(() => new SearchLimits(null!));
    }

    [Fact]
    public void HybridShortlistPreservesOverridesAndTheRequestedLimit()
    {
        var limits = new SearchLimits(new(2), new(3), new(7));
        Assert.Equal(new SearchLimits(new(50), new(3), new(7)), limits.ForHybrid());
        Assert.Equal(2, limits.Results.Value);
        Assert.Equal(100, new SearchLimits(new(100)).ForHybrid().Results.Value);
        Assert.Throws<ArgumentException>(() => new SearchLimits(new(101)).ForHybrid());
    }
}
