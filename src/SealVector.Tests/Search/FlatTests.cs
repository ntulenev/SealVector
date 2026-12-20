using SealVector.Models.Collections;
using SealVector.Models.Search;

namespace SealVector.Tests.Search;

[Trait("Category", "Unit")]
public sealed class FlatTests
{
    [Theory]
    [InlineData(DistanceMetric.Cosine)]
    [InlineData(DistanceMetric.DotProduct)]
    [InlineData(DistanceMetric.Euclidean)]
    public void EmptyVectorsAreInvalidEvenWithMatchingWidthsAndNoClubs(DistanceMetric metric)
    {
        Assert.Throws<ArgumentException>(() => VectorMath.Score([], [], metric));
        Assert.Throws<ArgumentException>(() => SimdMath.Score([], [], metric));
        Assert.Throws<ArgumentException>(() => FlatIndex.Search([], [], 1, metric));
    }

    [Fact]
    public void KnownAnglesAndLengths()
    {
        float[] east = [1, 0];
        double Cos(float[] b)
        {
            return VectorMath.Score(east, b, DistanceMetric.Cosine);
        }
        Assert.Equal(1, Cos(east));
        Assert.Equal(1, Cos([8, 0]));
        Assert.Equal(0, Cos([0, 1]));
        Assert.Equal(-1, Cos([-1, 0]));
        Assert.Equal(0.6, Cos([3, 4]), 10);
        Assert.Equal(5, VectorMath.Score(east, [4, 4], DistanceMetric.Euclidean));
        Assert.Equal(3, VectorMath.Score(east, [3, 4], DistanceMetric.DotProduct));
        Assert.Equal(Cos([0.6f, 0.8f]), VectorMath.Score(east, [0.6f, 0.8f], DistanceMetric.DotProduct), 6);
        Assert.Throws<ArgumentException>(() => Cos([0, 0]));
        Assert.Throws<ArgumentException>(() => Cos([1]));
        Assert.Throws<ArgumentException>(() => Cos([1, float.NaN]));
        Assert.Throws<ArgumentException>(() => Cos([1, float.PositiveInfinity]));
        Assert.Throws<ArgumentOutOfRangeException>(() => FlatIndex.Search([], east, 0));
        VectorRecord[] teams = [new("c", "City", [0, 1]), new("a", "United", east), new("b", "Leeds", [3, 4])];
        Assert.Equal(["a", "b", "c"], FlatIndex.Search(teams, east, 5).Select(hit => hit.Id));
    }

    [Theory]
    [InlineData(DistanceMetric.Cosine)]
    [InlineData(DistanceMetric.DotProduct)]
    [InlineData(DistanceMetric.Euclidean)]
    public void HeapAgreesWithSortIncludingTies(DistanceMetric metric)
    {
        var random = new Random(17);
        float[] query = [3, -1];
        var rows = Enumerable.Range(1, 120).Select(i =>
            new VectorRecord($"club-{i}", "Club", [random.Next(1, 5), random.Next(-4, 4)])).ToArray();
        var sorted = rows.OrderBy(r => VectorMath.Score(r.Vector.AsSpan(), query, metric)
            * (metric == DistanceMetric.Euclidean ? 1 : -1)).ThenBy(r => r.Id, StringComparer.Ordinal);
        for (var k = 1; k <= 125; k++)
        {
            Assert.Equal(sorted.Take(k).Select(x => x.Id), FlatIndex.Search(rows, query, k, metric).Select(x => x.Id));
        }
    }
}
