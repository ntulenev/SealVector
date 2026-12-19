namespace SealVector;

/// <summary>Orders a better neighbor above a worse one for a bounded min-heap.</summary>
/// <param name="Row">Source document.</param>
/// <param name="Quality">Similarity or negated distance.</param>
internal readonly record struct Neighbor(VectorRecord Row, double Quality) : IComparable<Neighbor>
{
    /// <inheritdoc/>
    public int CompareTo(Neighbor other)
    {
        var order = Quality.CompareTo(other.Quality);
        return order != 0 ? order : string.CompareOrdinal(other.Row.Id, Row.Id);
    }

    internal static Neighbor Evaluate(VectorRecord row, ReadOnlySpan<float> query, DistanceMetric metric)
    {
        var score = VectorMath.Measure(query, row.Vector.AsSpan(), metric);
        return new Neighbor(row, metric == DistanceMetric.Euclidean ? -score : score);
    }
}
