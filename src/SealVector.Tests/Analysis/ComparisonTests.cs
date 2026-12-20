using SealVector.Models.Analysis;
using SealVector.Models.Collections;
using SealVector.Models.Search;

namespace SealVector.Tests.Analysis;

[Trait("Category", "Unit")]
public sealed class ComparisonTests
{
    [Fact]
    public void ReplacingATeamDoesNotInflateRecallOrPayload()
    {
        VectorRecord[] writes =
        [
            new("mun", "Man Utd", [1, 0]),
            new("mun", "Manchester United", [0, 1]),
            new("lee", "Leeds United", [1, 0])
        ];
        var results = Comparison.Run(new(new("clubs", 2)), writes, [[1, 0]], 5);
        Assert.All(results, result => Assert.InRange(result.Recall, 0, 1));
        Assert.Equal(16, results.Single(r => r.Variant == "Flat").PayloadBytes);
        Assert.Equal(16, results.Single(r => r.Variant == "Packed · Float32").PayloadBytes);
        Assert.Equal(8, results.Single(r => r.Variant == "Packed · Half").PayloadBytes);
        Assert.Equal(12, results.Single(r => r.Variant == "Packed · Int8").PayloadBytes);
    }

    [Theory]
    [InlineData(DistanceMetric.Cosine)]
    [InlineData(DistanceMetric.DotProduct)]
    [InlineData(DistanceMetric.Euclidean)]
    public void ExhaustiveVariantsRecoverTheSameTeams(DistanceMetric metric)
    {
        var teams = Enumerable.Range(1, 12).Select(i => new VectorRecord($"club-{i}", $"Club {i}", [i, 1])).ToArray();
        var results = Comparison.Run(new(new("clubs", 2), metric), teams, [[2, 1], [6, 1]], 3);
        Assert.Equal(13, results.Select(r => r.Variant).Distinct().Count());
        foreach (var name in new[] { "Flat", "IVF · p8", "Packed · Float32", "Packed · Half" })
        {
            Assert.Equal(1, results.Single(r => r.Variant == name).Recall);
        }
        Assert.Equal(teams.Length, results.Single(r => r.Variant == "IVF · p8").Lists.Sum());
        Assert.All(results, measurement =>
        {
            Assert.InRange(measurement.Recall, 0, 1);
            Assert.True(measurement.P95Us >= measurement.P50Us);
            Assert.True(measurement.BuildMs >= 0);
            Assert.True(measurement.BuildAllocated >= 0);
        });
    }

    [Theory]
    [InlineData(DistanceMetric.Cosine)]
    [InlineData(DistanceMetric.DotProduct)]
    [InlineData(DistanceMetric.Euclidean)]
    public void PackedScansPreserveRawScoresAndOrdinalTies(DistanceMetric metric)
    {
        VectorRecord[] clubs =
        [
            new("mun", "Manchester United", [-1, 0]),
            new("new", "Newcastle United", [0, 1]),
            new("lee", "Leeds United", [0, 1])
        ];
        float[] query = [1, 0];
        var expected = FlatIndex.Search(clubs, query, 3, metric);
        Assert.Equal(["lee", "new", "mun"], expected.Select(h => h.Id));
        foreach (var precision in Enum.GetValues<Precision>())
        {
            var packed = new PackedIndex(clubs, precision, metric);
            var results = packed.Search(query, 3);
            Assert.Equal(expected.Select(h => h.Id), results.Select(h => h.Id));
            Assert.Equal(expected.Select(h => h.Score), results.Select(h => h.Score));
            Assert.Equal(VectorMath.Score(query, [-1, 0], metric), results[^1].Score);
        }
    }
}
