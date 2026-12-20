using SealVector.Models.Collections;

namespace SealVector.Models.Search;

/// <summary>
/// Scans every supplied document and retains the best K.
/// </summary>
public static class FlatIndex
{
    /// <summary>
    /// Ranks matching rows, breaking ties by ordinal identifier.
    /// </summary>
    /// <param name="rows">
    /// Documents to compare.
    /// </param>
    /// <param name="query">
    /// Query in the same vector space.
    /// </param>
    /// <param name="topK">
    /// Maximum number of hits.
    /// </param>
    /// <param name="metric">
    /// Score function.
    /// </param>
    public static Hit[] Search(IEnumerable<VectorRecord> rows, ReadOnlySpan<float> query, int topK,
        DistanceMetric metric = DistanceMetric.Cosine)
    {
        ArgumentNullException.ThrowIfNull(rows);
        VectorMath.Validate(query, query.Length, metric);
        return Rank(rows, query, new ResultLimit(topK), metric, validate: true);
    }

    /// <summary>
    /// Keeps the best matches from a candidate scan in metric order.
    /// </summary>
    /// <param name="rows">
    /// Candidate records selected by the search strategy.
    /// </param>
    /// <param name="query">
    /// Query coordinates in the collection vector space.
    /// </param>
    /// <param name="topK">
    /// Maximum number of hits to return.
    /// </param>
    /// <param name="metric">
    /// Metric that determines the score and ranking direction.
    /// </param>
    /// <param name="validate">
    /// Whether to validate each candidate vector before scoring.
    /// </param>
    internal static Hit[] Rank(IEnumerable<VectorRecord> rows, ReadOnlySpan<float> query, ResultLimit topK,
        DistanceMetric metric, bool validate = false)
    {
        var heap = new TopK(topK);
        foreach (var row in rows)
        {
            if (validate)
            {
                ArgumentNullException.ThrowIfNull(row);
                VectorMath.Validate(row.Vector.AsSpan(), query.Length, metric);
            }
            heap.Offer(Neighbor.Evaluate(row, query, metric));
        }
        return heap.Drain(metric);
    }
}
