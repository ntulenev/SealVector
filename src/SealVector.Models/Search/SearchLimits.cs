namespace SealVector.Models.Search;

/// <summary>
/// Keeps the result count separate from IVF and HNSW exploration budgets.
/// </summary>
public sealed record SearchLimits
{
    /// <summary>
    /// Sets a result limit with optional per-index overrides.
    /// </summary>
    /// <param name="results">
    /// Maximum number of hits.
    /// </param>
    /// <param name="probes">
    /// IVF list count, or null to use the collection default.
    /// </param>
    /// <param name="width">
    /// Graph search frontier, or null to use the collection default.
    /// </param>
    public SearchLimits(ResultLimit results, ProbeCount? probes = null, SearchWidth? width = null)
    {
        ArgumentNullException.ThrowIfNull(results);
        Results = results;
        Probes = probes;
        Width = width;
    }

    /// <summary>
    /// Expands the vector shortlist before lexical reranking.
    /// </summary>
    public SearchLimits ForHybrid()
    {
        if (Results.Value > MAX_HYBRID_RESULTS)
        {
            throw new ArgumentException("Hybrid search supports at most 100 results.");
        }
        return Results.Value >= SHORTLIST_SIZE ? this : new(new(SHORTLIST_SIZE), Probes, Width);
    }

    /// <summary>
    /// Converts numeric search arguments into validated limits.
    /// </summary>
    /// <param name="results">
    /// Requested result count.
    /// </param>
    /// <param name="probes">
    /// Optional IVF probe count.
    /// </param>
    /// <param name="width">
    /// Optional HNSW search width.
    /// </param>
    internal static SearchLimits From(ResultLimit results, int? probes, int? width) =>
        new(results, probes.HasValue ? new(probes.Value) : null, width.HasValue ? new(width.Value) : null);

    /// <summary>
    /// Maximum number of ranked hits.
    /// </summary>
    public ResultLimit Results { get; }

    /// <summary>
    /// Optional IVF partition budget.
    /// </summary>
    public ProbeCount? Probes { get; }

    /// <summary>
    /// Optional graph frontier budget.
    /// </summary>
    public SearchWidth? Width { get; }

    private const int SHORTLIST_SIZE = 50;
    private const int MAX_HYBRID_RESULTS = 100;
}
