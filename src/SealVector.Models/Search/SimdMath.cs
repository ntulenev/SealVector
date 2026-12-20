using System.Numerics;

namespace SealVector.Models.Search;

/// <summary>
/// Widened SIMD arithmetic with a scalar tail for arbitrary vector widths.
/// </summary>
public static class SimdMath
{
    /// <summary>
    /// Computes a validated score with hardware acceleration when available.
    /// </summary>
    /// <param name="a">
    /// First vector.
    /// </param>
    /// <param name="b">
    /// Second vector.
    /// </param>
    /// <param name="metric">
    /// Ranking function.
    /// </param>
    public static double Score(ReadOnlySpan<float> a, ReadOnlySpan<float> b, DistanceMetric metric)
    {
        VectorMath.Validate(a, b.Length, metric);
        VectorMath.Validate(b, a.Length, metric);
        return Measure(a, b, metric);
    }

    /// <summary>
    /// Evaluates the selected metric with vectorized arithmetic where available.
    /// </summary>
    /// <param name="a">
    /// Left vector in the comparison.
    /// </param>
    /// <param name="b">
    /// Right vector in the comparison.
    /// </param>
    /// <param name="metric">
    /// Metric that determines the score and ranking direction.
    /// </param>
    internal static double Measure(ReadOnlySpan<float> a, ReadOnlySpan<float> b, DistanceMetric metric)
    {
        var width = Vector<float>.Count;
        if (!Vector.IsHardwareAccelerated || a.Length < width)
        {
            return VectorMath.Measure(a, b, metric);
        }
        var product = Vector<double>.Zero;
        var left = product;
        var right = product;
        var i = 0;
        for (; i <= a.Length - width; i += width)
        {
            Vector.Widen(new Vector<float>(a.Slice(i, width)), out var x, out var u);
            Vector.Widen(new Vector<float>(b.Slice(i, width)), out var y, out var v);
            if (metric == DistanceMetric.Euclidean)
            {
                product += (x - y) * (x - y) + (u - v) * (u - v);
                continue;
            }
            product += x * y + u * v;
            if (metric == DistanceMetric.Cosine)
            {
                left += x * x + u * u;
                right += y * y + v * v;
            }
        }
        double score = Vector.Sum(product), normA = Vector.Sum(left), normB = Vector.Sum(right);
        for (; i < a.Length; i++)
        {
            double x = a[i], y = b[i];
            score += metric == DistanceMetric.Euclidean ? (x - y) * (x - y) : x * y;
            normA += x * x;
            normB += y * y;
        }
        return metric switch
        {
            DistanceMetric.Euclidean => Math.Sqrt(score),
            DistanceMetric.Cosine => score / Math.Sqrt(normA * normB),
            _ => score
        };
    }
}
