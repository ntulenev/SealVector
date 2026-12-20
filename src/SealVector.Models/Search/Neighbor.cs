using SealVector.Models.Collections;

namespace SealVector.Models.Search;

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

    /// <summary>
    /// Scores a record using its stored vector and orients the result for heap comparisons.
    /// </summary>
    /// <param name="row">
    /// Record to index or score.
    /// </param>
    /// <param name="query">
    /// Query coordinates in the collection vector space.
    /// </param>
    /// <param name="metric">
    /// Metric that determines the score and ranking direction.
    /// </param>
    internal static Neighbor Evaluate(VectorRecord row, ReadOnlySpan<float> query, DistanceMetric metric) =>
        Evaluate(row, query, row.Vector.AsSpan(), metric);

    /// <summary>
    /// Scores a record against supplied coordinates and orients the result for heap comparisons.
    /// </summary>
    /// <param name="row">
    /// Record to index or score.
    /// </param>
    /// <param name="query">
    /// Query coordinates in the collection vector space.
    /// </param>
    /// <param name="coordinates">
    /// Candidate coordinates aligned with the query.
    /// </param>
    /// <param name="metric">
    /// Metric that determines the score and ranking direction.
    /// </param>
    internal static Neighbor Evaluate(VectorRecord row, ReadOnlySpan<float> query,
        ReadOnlySpan<float> coordinates, DistanceMetric metric)
    {
        var score = SimdMath.Measure(query, coordinates, metric);
        return new Neighbor(row, Orient(score, metric));
    }

    /// <summary>
    /// Converts heap quality back to a similarity or distance for the search result.
    /// </summary>
    /// <param name="metric">
    /// Metric that determines the score and ranking direction.
    /// </param>
    internal Hit ToHit(DistanceMetric metric) => new(Row.Id, Row.Text, Row.Metadata, Orient(Quality, metric));

    // Negating distance converts it to heap quality and also reverses that conversion on output.
    private static double Orient(double value, DistanceMetric metric) =>
        metric == DistanceMetric.Euclidean ? -value : value;
}
