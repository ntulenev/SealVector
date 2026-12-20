using SealVector.Models.Search;

namespace SealVector.Tests.Search;

[Trait("Category", "Unit")]
public sealed class SimdTests
{
    [Fact]
    public void AgreesWithScalarIncludingNonAlignedTail()
    {
        var random = new Random(11);
        foreach (var width in new[] { 1, 7, 16, 31, 256, 1536 })
        {
            float[] a = [.. Enumerable.Range(0, width).Select(_ => random.NextSingle() - 0.5f)];
            float[] b = [.. a.Reverse()];
            foreach (var metric in Enum.GetValues<DistanceMetric>())
            {
                Assert.Equal(VectorMath.Score(a, b, metric), SimdMath.Score(a, b, metric), 10);
            }
        }
        float[] large = Enumerable.Repeat(float.MaxValue, 32).ToArray();
        Assert.Equal(1, SimdMath.Score(large, large, DistanceMetric.Cosine), 12);
    }
}
