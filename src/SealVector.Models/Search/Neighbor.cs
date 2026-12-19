namespace SealVector;

/// <summary>
/// Orders a better neighbor above a worse one for a bounded min-heap.
/// </summary>
/// <param name="Row">
/// Source document.
/// </param>
/// <param name="Quality">
/// Similarity or negated distance.
/// </param>
internal readonly record struct Neighbor(VectorRecord Row, double Quality) : IComparable<Neighbor>
{
    /// <inheritdoc/>
    public int CompareTo(Neighbor other)
    {
        var order = Quality.CompareTo(other.Quality);
        return order != 0 ? order : string.CompareOrdinal(other.Row.Id, Row.Id);
    }

    internal static Neighbor Evaluate(VectorRecord row, ReadOnlySpan<float> query, DistanceMetric metric) =>
        Evaluate(row, query, row.Vector.AsSpan(), metric);

    internal static Neighbor Evaluate(VectorRecord row, ReadOnlySpan<float> query,
        ReadOnlySpan<float> coordinates, DistanceMetric metric)
    {
        var score = SimdMath.Measure(query, coordinates, metric);
        return new Neighbor(row, Orient(score, metric));
    }

    internal Hit ToHit(DistanceMetric metric) => new(Row.Id, Row.Text, Row.Metadata, Orient(Quality, metric));

    // Negating distance converts it to heap quality and also reverses that conversion on output.
    private static double Orient(double value, DistanceMetric metric) =>
        metric == DistanceMetric.Euclidean ? -value : value;
}
