using System.Numerics;

using SealVector.Models.Collections;
using SealVector.Models.Search;

namespace SealVector.Tests.Search;

[Trait("Category", "Unit")]
public sealed class RankingProperties
{
    [Theory]
    [InlineData(float.NegativeInfinity)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NaN)]
    public void NeitherOperandMayIntroduceNonfiniteScores(float invalid)
    {
        float[] good = [1, 0];
        float[] bad = [invalid, 1];
        foreach (var metric in Enum.GetValues<DistanceMetric>())
        {
            var failure = Assert.Throws<ArgumentException>(() => VectorMath.Score(bad, good, metric));
            Assert.Contains("finite", failure.Message);
            Assert.Throws<ArgumentException>(() => SimdMath.Score(bad, good, metric));
            Assert.Throws<ArgumentException>(() => SimdMath.Score(good, bad, metric));
            VectorRecord[] clubs = [new("lee", "Leeds United", bad)];
            Assert.Throws<ArgumentException>(() => FlatIndex.Search(clubs, good, 1, metric));
        }
    }

    [Fact]
    public void InvalidScanInputsExplainTheRequiredCorrection()
    {
        Assert.Throws<ArgumentNullException>(() => FlatIndex.Search(null!, [1, 0], 1));
        var empty = Assert.Throws<ArgumentException>(() => FlatIndex.Search([], [], 1));
        Assert.Contains("non-empty", empty.Message);
        var zero = Assert.Throws<ArgumentException>(() => FlatIndex.Search([], [0, 0], 1));
        Assert.Contains("nonzero", zero.Message);
    }

    [Theory]
    [InlineData(101)]
    [InlineData(371)]
    [InlineData(2026)]
    public void FullScansAgreeWithIndependentArithmeticUnderPermutation(int seed)
    {
        var random = new Random(seed);
        var lane = Vector<float>.Count;
        int[] widths = [1, lane - 1, lane, lane + 1, lane * 2, lane * 3 + 1, 63, 128];
        foreach (var width in widths)
        {
            float[] Generate()
            {
                var values = Enumerable.Range(0, width).Select(_ => (float)random.Next(-9, 10)).ToArray();
                values[^1] = random.Next(1, 6);
                return values;
            }
            var query = Generate();
            var players = Enumerable.Range(0, random.Next(4, 35))
                .Select(i => new VectorRecord($"player-{i}", $"Player {i}", Generate())).ToArray();
            players[0] = new("twin", "Twin", players[^1].Vector.AsSpan());
            var shuffled = players.ToArray();
            random.Shuffle(shuffled);
            foreach (var metric in Enum.GetValues<DistanceMetric>())
            {
                var ranked = players.Select(p => (p.Id, Score: Reference(query, p.Vector.ToArray(), metric)))
                    .OrderBy(p => metric == DistanceMetric.Euclidean ? p.Score : -p.Score)
                    .ThenBy(p => p.Id, StringComparer.Ordinal).ToArray();
                foreach (var k in new[] { 1, 2, players.Length / 2, players.Length, players.Length + 1 })
                {
                    var hits = FlatIndex.Search(shuffled, query, k, metric);
                    Assert.Equal(ranked.Take(k).Select(p => p.Id), hits.Select(hit => hit.Id));
                    for (var i = 0; i < hits.Length; i++)
                    {
                        Assert.Equal(ranked[i].Score, hits[i].Score, 10);
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData(19)]
    [InlineData(737)]
    public void NormScalingAndSymmetryHoldAcrossSignedVectors(int seed)
    {
        var random = new Random(seed);
        for (var i = 1; i <= 64; i++)
        {
            var a = Enumerable.Range(0, i).Select(_ => random.NextSingle() - 0.5f).ToArray();
            var b = Enumerable.Range(0, i).Select(_ => random.NextSingle() - 0.5f).ToArray();
            foreach (var metric in Enum.GetValues<DistanceMetric>())
            {
                var expected = Reference(a, b, metric);
                Assert.Equal(expected, VectorMath.Score(a, b, metric), 10);
                Assert.Equal(expected, SimdMath.Score(b, a, metric), 10);
                var scaled = a.Select(x => 2 * x).ToArray();
                var factor = metric == DistanceMetric.DotProduct ? 4 : metric == DistanceMetric.Cosine ? 1 : 2;
                Assert.Equal(expected * factor, SimdMath.Score(scaled, b.Select(x => 2 * x).ToArray(), metric), 10);
            }
        }
    }

    private static double Reference(float[] a, float[] b, DistanceMetric metric)
    {
        var pairs = a.Zip(b, (x, y) => ((double)x, (double)y)).ToArray();
        if (metric == DistanceMetric.Euclidean)
        {
            return Math.Sqrt(pairs.Sum(p => Math.Pow(p.Item1 - p.Item2, 2)));
        }
        var product = pairs.Sum(p => p.Item1 * p.Item2);
        return metric == DistanceMetric.DotProduct ? product
            : product / Math.Sqrt(a.Sum(x => (double)x * x) * b.Sum(y => (double)y * y));
    }
}
