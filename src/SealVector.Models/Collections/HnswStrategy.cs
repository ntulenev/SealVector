using SealVector.Models.Search;

namespace SealVector.Models.Collections;

/// <summary>
/// Maintains graph links incrementally and resolves filtered shortfalls against active records.
/// </summary>
internal sealed class HnswStrategy : IIndexStrategy
{
    /// <summary>
    /// Attaches the Hnsw strategy to the records owned by this collection.
    /// </summary>
    /// <param name="rows">
    /// Live records owned by the collection.
    /// </param>
    /// <param name="spec">
    /// Graph tuning and vector space.
    /// </param>
    /// <param name="width">
    /// Default search width.
    /// </param>
    /// <param name="restored">
    /// Previously validated graph.
    /// </param>
    internal HnswStrategy(IReadOnlyCollection<VectorRecord> rows, CollectionSpec spec,
        SearchWidth width, HnswIndex? restored = null)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(width);
        _rows = rows;
        _spec = spec;
        _width = width;
        _graph = restored;
    }

    /// <inheritdoc/>
    public IEnumerable<VectorRecord> Candidates(ReadOnlySpan<float> query, SearchLimits limits,
        IReadOnlyDictionary<string, string>? filter)
    {
        ArgumentNullException.ThrowIfNull(limits);
        _graph ??= new HnswIndex(_spec, _rows);
        var frontier = (limits.Width ?? _width).ForResults(limits.Results);
        var candidates = FlatStrategy.Matching(_graph.Probe(query, frontier), filter).ToArray();
        if (candidates.Length < Math.Min(limits.Results.Value, _rows.Count))
        {
            return FlatStrategy.Matching(_rows.ToArray(), filter);
        }
        return candidates;
    }

    /// <inheritdoc/>
    public void Upsert(VectorRecord row) => _graph?.Insert(row);

    /// <inheritdoc/>
    public void Delete(RecordId key) => _graph?.Delete(key);

    /// <inheritdoc/>
    public void Rebuild() => _graph = new HnswIndex(_spec, _rows);

    private HnswIndex? _graph;
    private readonly IReadOnlyCollection<VectorRecord> _rows;
    private readonly CollectionSpec _spec;
    private readonly SearchWidth _width;
}
