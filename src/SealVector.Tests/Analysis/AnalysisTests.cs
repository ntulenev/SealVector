using SealVector.Models.Analysis;
using SealVector.Models.Collections;
using SealVector.Models.Search;

namespace SealVector.Tests.Analysis;

[Trait("Category", "Unit")]
public sealed class AnalysisTests
{
    [Fact]
    public void EqualEigenvaluesPreserveBothDimensionsAndPairwiseDistances()
    {
        VectorRecord[] clubs =
        [
            new("mun", "United", [1, 0]), new("lee", "Leeds", [-1, 0]),
            new("mci", "City", [0, 1]), new("ars", "Arsenal", [0, -1])
        ];
        var points = Projection.Pca(clubs);
        Assert.Equal(points, Projection.Pca(clubs));
        for (var i = 0; i < clubs.Length; i++)
        {
            for (var j = 0; j < i; j++)
            {
                var expected = VectorMath.Score(clubs[i].Vector.AsSpan(), clubs[j].Vector.AsSpan(),
                    DistanceMetric.Euclidean);
                var dx = points[i].X - points[j].X;
                var dy = points[i].Y - points[j].Y;
                Assert.Equal(expected, Math.Sqrt(dx * dx + dy * dy), 9);
            }
        }
    }

    [Theory]
    [InlineData(100000f)]
    [InlineData(float.Epsilon)]
    public void UnsupportedHalfRangeDoesNotDiscardOtherMeasurements(float coordinate)
    {
        VectorRecord[] clubs = [new("mun", "United", [coordinate, 0])];
        var results = Comparison.Run(new(new("test", 2)), clubs, [[1, 0]], 1);
        Assert.DoesNotContain(results, m => m.Variant == "Packed · Half");
        Assert.Equal(12, results.Length);
        Assert.All(results, m => Assert.Equal(1, m.Recall));
    }

    [Fact]
    public void CentersLineAndHandlesDegenerateProjection()
    {
        VectorRecord[] rows = [new("a", "United", [1, 0]), new("b", "Leeds", [3, 0]), new("c", "City", [5, 0])];
        var points = Projection.Pca(rows);
        Assert.Equal(2, Math.Abs(points[0].X), 9);
        Assert.Equal(0, points[1].X, 9);
        Assert.All(points, p => Assert.Equal(0, p.Y, 9));
        Assert.Equal(0, Projection.Pca([rows[0]])[0].X);
        Assert.Empty(Projection.Pca([]));
    }

    [Theory]
    [InlineData(Precision.Float32, 24)]
    [InlineData(Precision.Half, 12)]
    [InlineData(Precision.Int8, 14)]
    public void PacksRowsAndRestoresScale(Precision precision, int size)
    {
        VectorRecord[] rows = [new("a", "United", [8, 0, 0]), new("b", "Leeds", [1, 1, 1])];
        var packed = new PackedIndex(rows, precision, DistanceMetric.DotProduct);
        Assert.Equal(size, packed.PayloadBytes);
        var best = packed.Search([1, 0, 0], 1).Single();
        Assert.Equal("a", best.Id);
        Assert.Equal(8, best.Score);
    }
}
