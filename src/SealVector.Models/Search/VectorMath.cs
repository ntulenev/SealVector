namespace SealVector.Models.Search;

/// <summary>
/// Reference arithmetic for dense vectors with double precision accumulation.
/// </summary>
public static class VectorMath
{
    /// <summary>
    /// Returns the original score, including positive Euclidean distances.
    /// </summary>
    /// <param name="a">
    /// First vector.
    /// </param>
    /// <param name="b">
    /// Second vector of matching width.
    /// </param>
    /// <param name="metric">
    /// Comparison function.
    /// </param>
    public static double Score(ReadOnlySpan<float> a, ReadOnlySpan<float> b, DistanceMetric metric)
    {
        Validate(a, b.Length, metric);
        Validate(b, a.Length, metric);
        return Measure(a, b, metric);
    }

    /// <summary>
    /// Checks vector width, finite coordinates and metric-specific constraints.
    /// </summary>
    /// <param name="values">
    /// Coordinates supplied by the caller.
    /// </param>
    /// <param name="dimensions">
    /// Coordinate count required by the vector space.
    /// </param>
    /// <param name="metric">
    /// Metric that determines the score and ranking direction.
    /// </param>
    internal static void Validate(ReadOnlySpan<float> values, int dimensions, DistanceMetric metric)
    {
        if (values.IsEmpty || values.Length != dimensions || !Enum.IsDefined(metric))
        {
            throw new ArgumentException("Expected a non-empty vector of the configured width and a valid metric.");
        }
        var nonzero = false;
        foreach (var value in values)
        {
            if (!float.IsFinite(value))
            {
                throw new ArgumentException("Coordinates must be finite.");
            }
            nonzero |= value != 0;
        }
        if (!nonzero && metric == DistanceMetric.Cosine)
        {
            throw new ArgumentException("Cosine requires a nonzero vector.");
        }
    }

    /// <summary>
    /// Computes the scalar reference score for a pair of validated vectors.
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
        double product = 0, left = 0, right = 0;
        for (var i = 0; i < a.Length; i++)
        {
            double x = a[i], y = b[i];
            product += metric == DistanceMetric.Euclidean ? (x - y) * (x - y) : x * y;
            if (metric == DistanceMetric.Cosine)
            {
                left += x * x;
                right += y * y;
            }
        }
        return metric switch
        {
            DistanceMetric.Euclidean => Math.Sqrt(product),
            DistanceMetric.Cosine => product / Math.Sqrt(left * right),
            _ => product
        };
    }
}
