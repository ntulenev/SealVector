using System.Collections.Immutable;

using SealVector.Models.Search;

namespace SealVector.Models.Collections;

/// <summary>
/// Owns record mutations and captures stable candidates for ranking outside the write lock.
/// </summary>
public sealed class VectorIndex
{
    /// <summary>
    /// Creates an empty collection.
    /// </summary>
    /// <param name="spec">
    /// Fixed vector space and search settings.
    /// </param>
    public VectorIndex(CollectionSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        (_probes, _width) = spec.Validate();
        Spec = spec;
        _strategy = spec.Index switch
        {
            IndexType.Ivf => new IvfStrategy(_rows.Values, spec.Clusters, _probes),
            IndexType.Hnsw => new HnswStrategy(_rows.Values, spec, _width),
            _ => new FlatStrategy(_rows.Values)
        };
    }

    /// <summary>
    /// Gets immutable collection settings.
    /// </summary>
    public CollectionSpec Spec { get; }

    /// <summary>
    /// Gets the number of active records.
    /// </summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _rows.Count;
            }
        }
    }

    /// <summary>
    /// Returns a stable snapshot of all active records.
    /// </summary>
    public ImmutableArray<VectorRecord> Snapshot() => Snapshot(int.MaxValue);

    /// <summary>
    /// Copies the current records only if the entire collection fits the caller's budget.
    /// </summary>
    /// <param name="maximum">
    /// Largest number of records that the caller can process.
    /// </param>
    public ImmutableArray<VectorRecord> Snapshot(int maximum)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximum);
        lock (_gate)
        {
            if (_rows.Count > maximum)
            {
                throw new ArgumentException($"The collection exceeds the limit of {maximum} records.");
            }
            return [.. _rows.Values];
        }
    }

    /// <summary>
    /// Looks up a document by its ordinal key.
    /// </summary>
    /// <param name="id">
    /// Document identifier.
    /// </param>
    public VectorRecord? Get(RecordId id)
    {
        ArgumentNullException.ThrowIfNull(id);
        lock (_gate)
        {
            return _rows.GetValueOrDefault(id);
        }
    }

    /// <summary>
    /// Checks coordinates against this index without changing its state.
    /// </summary>
    /// <param name="vector">
    /// Coordinates supplied by the caller.
    /// </param>
    public void ValidateVector(ReadOnlySpan<float> vector) =>
        VectorMath.Validate(vector, Spec.Space.Dimensions, Spec.Metric);

    /// <summary>
    /// Replaces the complete document with this key.
    /// </summary>
    /// <param name="row">
    /// Validated document in this collection's vector space.
    /// </param>
    public void UpsertVector(VectorRecord row) => UpsertBatch([row]);

    /// <summary>
    /// Validates an entire import before applying any changes.
    /// </summary>
    /// <param name="rows">
    /// Documents in write order. The last duplicate wins.
    /// </param>
    public void UpsertBatch(IEnumerable<VectorRecord> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var batch = rows.ToArray();
        foreach (var row in batch)
        {
            ArgumentNullException.ThrowIfNull(row);
            ValidateVector(row.Vector.AsSpan());
        }
        lock (_gate)
        {
            EnsureActive();
            foreach (var row in batch)
            {
                _strategy.Upsert(row);
                _rows[row.Key] = row;
            }
        }
    }

    /// <summary>
    /// Removes an existing record and reports whether it existed.
    /// </summary>
    /// <param name="id">
    /// Document key.
    /// </param>
    public bool Delete(RecordId id)
    {
        ArgumentNullException.ThrowIfNull(id);
        lock (_gate)
        {
            EnsureActive();
            _strategy.Delete(id);
            return _rows.Remove(id);
        }
    }

    /// <summary>
    /// Builds or rebuilds derived search data from current records.
    /// </summary>
    public void Rebuild()
    {
        lock (_gate)
        {
            _strategy.Rebuild();
        }
    }

    /// <summary>
    /// Returns observed sizes of the trained inverted lists.
    /// </summary>
    public int[] ClusterSizes()
    {
        lock (_gate)
        {
            return _strategy is IvfStrategy ivf ? ivf.Sizes() : [];
        }
    }

    /// <summary>
    /// Searches by vector without calling an embedding provider.
    /// </summary>
    /// <param name="query">
    /// Coordinates in this collection's space.
    /// </param>
    /// <param name="topK">
    /// Maximum hits.
    /// </param>
    /// <param name="filter">
    /// All pairs must be present and equal.
    /// </param>
    /// <param name="probes">
    /// Optional number of nearest IVF partitions to search.
    /// </param>
    /// <param name="efSearch">
    /// Optional width of the HNSW candidate set.
    /// </param>
    public Hit[] SearchVector(ReadOnlySpan<float> query, int topK,
        IReadOnlyDictionary<string, string>? filter = null, int? probes = null, int? efSearch = null)
        => Search(query, SearchLimits.From(new ResultLimit(topK), probes, efSearch), filter);

    /// <summary>
    /// Searches with typed result and exploration limits, applying collection defaults for omitted values.
    /// </summary>
    /// <param name="query">
    /// Coordinates in this collection’s vector space.
    /// </param>
    /// <param name="limits">
    /// Validated result and exploration budgets.
    /// </param>
    /// <param name="filter">
    /// Required metadata values.
    /// </param>
    public Hit[] Search(ReadOnlySpan<float> query, SearchLimits limits,
        IReadOnlyDictionary<string, string>? filter = null)
    {
        ArgumentNullException.ThrowIfNull(limits);
        ValidateVector(query);
        IEnumerable<VectorRecord> candidates;
        lock (_gate)
        {
            candidates = _strategy.Candidates(query, limits, filter);
        }
        return FlatIndex.Rank(candidates, query, limits.Results, Spec.Metric);
    }

    /// <summary>
    /// Closes this catalog generation to writes while preserving previously acquired read handles.
    /// </summary>
    internal void Detach()
    {
        lock (_gate)
        {
            _detached = true;
        }
    }

    private void EnsureActive()
    {
        if (_detached)
        {
            throw new InvalidOperationException("The collection was dropped. Open the current collection and retry.");
        }
    }

    // Restoration runs on a private, newly loaded index before publication.
    /// <summary>
    /// Restores the inverted lists that refer to the current record snapshot.
    /// </summary>
    /// <param name="lists">
    /// Saved centroids and record positions for each partition.
    /// </param>
    internal void RestorePartitions(IReadOnlyList<InvertedList> lists) =>
        _strategy = new IvfStrategy(_rows.Values, Spec.Clusters, _probes, new IvfIndex(Spec, Snapshot(), lists));

    /// <summary>
    /// Restores graph connectivity from vertices ordered like the current record snapshot.
    /// </summary>
    /// <param name="vertices">
    /// Saved graph levels and links in snapshot order.
    /// </param>
    internal void RestoreGraph(IReadOnlyList<VertexLinks> vertices) =>
        _strategy = new HnswStrategy(_rows.Values, Spec, _width, new HnswIndex(Spec, Snapshot(), vertices));

    private bool _detached;
    private readonly ProbeCount _probes;
    private readonly SearchWidth _width;
    private IIndexStrategy _strategy;
    private readonly Lock _gate = new();
    private readonly Dictionary<RecordId, VectorRecord> _rows = [];
}
