namespace SealVector.Tests;

public sealed class AnalysisTests
{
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
