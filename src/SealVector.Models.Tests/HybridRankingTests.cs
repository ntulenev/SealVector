using System.Collections.Immutable;

using SealVector.Models.Search;

namespace SealVector.Models.Tests;

[Trait("Category", "Unit")]
public sealed class HybridRankingTests
{
    [Theory]
    [InlineData("Man Utd", "MAN-UTD!", 1)]
    [InlineData("York", "YORK2", 0.8)]
    [InlineData("York", "Fork", 0.75)]
    [InlineData("York", "Yrok", 0.5)]
    [InlineData("FC", "AFC", 0.6666666666666666)]
    [InlineData("Leeds", "Hull", 0)]
    [InlineData("U21", "U21", 1)]
    [InlineData("...", "FC", 0)]
    [InlineData("", "", 0)]
    public void LabelSimilarityCountsEditsAfterNormalization(string left, string right, double expected)
    {
        Assert.Equal(expected, HybridRanking.Lexical(left, right), 12);
        Assert.Equal(expected, HybridRanking.Lexical(right, left), 12);
    }

    [Fact]
    public void InputBudgetIsCheckedBeforeRemovingPunctuation()
    {
        var label = new string('A', 256);
        Assert.Equal(1, HybridRanking.Lexical(label, label));
        Assert.Equal(0, HybridRanking.Lexical(label + "-", label));
        Assert.Equal(0, HybridRanking.Lexical(label, label + "-"));
    }

    [Theory]
    [InlineData(DistanceMetric.Cosine, -1.01, 0)]
    [InlineData(DistanceMetric.Cosine, 0.5, 0.75)]
    [InlineData(DistanceMetric.Cosine, 1.01, 1)]
    [InlineData(DistanceMetric.DotProduct, -1, 0.25)]
    [InlineData(DistanceMetric.DotProduct, 1, 0.75)]
    [InlineData(DistanceMetric.Euclidean, 3, 0.25)]
    public void CombinesIndependentEvidenceWithoutChangingRawScore(DistanceMetric metric, double raw, double scaled)
    {
        var row = Club("y", "York", raw);
        var hit = Assert.Single(HybridRanking.Rank("York2", [row], metric, 1));
        var evidence = Assert.IsType<HybridEvidence>(hit.Hybrid);
        Assert.Equal(scaled, evidence.Vector, 12);
        Assert.Equal(0.8, evidence.Lexical, 12);
        Assert.Equal((scaled + 0.8) / 2, evidence.Combined, 12);
        Assert.Equal(raw, hit.Score);
        Assert.Null(row.Hybrid);
    }

    [Fact]
    public void SortsByCombinedScoreThenOrdinalIdBeforeTakingTheLimit()
    {
        Hit[] rows = [Club("a", "Hull", 1), Club("y", "York", 0.6), Club("Y", "York", 0.6)];
        foreach (var ordering in new[] { rows, rows.Reverse().ToArray() })
        {
            var ranked = HybridRanking.Rank("York", ordering, DistanceMetric.Cosine, 2);
            Assert.Equal(["Y", "y"], ranked.Select(hit => hit.Id));
        }
    }

    [Fact]
    public void InvalidRequestsCannotProduceMisleadingEvidence()
    {
        const DistanceMetric METRIC = DistanceMetric.Cosine;
        Hit[] clubs = [Club("y", "York", 1)];
        Assert.Throws<ArgumentNullException>(() => HybridRanking.Lexical(null!, "York"));
        Assert.Throws<ArgumentNullException>(() => HybridRanking.Lexical("York", null!));
        Assert.Throws<ArgumentNullException>("hits", () => HybridRanking.Rank("York", null!, METRIC, 1));
        Assert.Throws<ArgumentException>(() => HybridRanking.Rank("   ", clubs, METRIC, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => HybridRanking.Rank("York", clubs, METRIC, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => HybridRanking.Rank("York", clubs, (DistanceMetric)99, 1));
        Assert.Throws<OperationCanceledException>(() => HybridRanking.Rank("York", clubs, METRIC, 1, new(true)));
    }

    private static Hit Club(string id, string name, double score) =>
        new(id, name, ImmutableDictionary<string, string>.Empty, score);
}
