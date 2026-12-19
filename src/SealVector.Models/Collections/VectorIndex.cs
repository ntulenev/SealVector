using System.Collections.Immutable;

namespace SealVector;

/// <summary>
/// Owns one vector space and serializes access to its mutable index.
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
    public ImmutableArray<VectorRecord> Snapshot()
    {
        lock (_gate)
        {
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
                _ivf = null;
                _graph?.Insert(row);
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
            _ivf = null;
            _graph?.Delete(id);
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
            _graph = Spec.Index == IndexType.Hnsw ? new HnswIndex(Spec, _rows.Values) : null;
            _ivf = Spec.Index == IndexType.Ivf ? new IvfIndex(_rows.Values, Spec.Clusters) : null;
        }
    }

    /// <summary>
    /// Returns observed sizes of the trained inverted lists.
    /// </summary>
    public int[] ClusterSizes()
    {
        lock (_gate)
        {
            return Spec.Index == IndexType.Ivf ? Ivf.Sizes : [];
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
        var topK = limits.Results;
        lock (_gate)
        {
            IEnumerable<VectorRecord> rows = Spec.Index switch
            {
                IndexType.Ivf => Ivf.Probe(query, limits.Probes ?? _probes),
                IndexType.Hnsw => (_graph ??= new HnswIndex(Spec, _rows.Values))
                    .Probe(query, (limits.Width ?? _width).ForResults(topK)),
                _ => _rows.Values
            };
            var hits = FlatIndex.Rank(ApplyFilter(rows, filter), query, topK, Spec.Metric);
            if (Spec.Index == IndexType.Hnsw && hits.Length < Math.Min(topK.Value, _rows.Count))
            {
                // A narrow frontier can be exhausted by tombstones or filter conflicts.
                return FlatIndex.Rank(ApplyFilter(_rows.Values, filter), query, topK, Spec.Metric);
            }
            return hits;
        }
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

    private static IEnumerable<VectorRecord> ApplyFilter(IEnumerable<VectorRecord> rows,
        IReadOnlyDictionary<string, string>? filter) =>
        filter is not { Count: > 0 } ? rows
            : rows.Where(r => filter.All(p => r.Metadata.TryGetValue(p.Key, out var value) && value == p.Value));

    // Restoration runs on a private, newly loaded index before publication.
    /// <summary>
    /// Restores the inverted lists that refer to the current record snapshot.
    /// </summary>
    /// <param name="lists">
    /// Saved centroids and record positions for each partition.
    /// </param>
    internal void RestorePartitions(IReadOnlyList<InvertedList> lists) =>
        _ivf = new IvfIndex(Spec, Snapshot(), lists);

    /// <summary>
    /// Restores graph connectivity from vertices ordered like the current record snapshot.
    /// </summary>
    /// <param name="vertices">
    /// Saved graph levels and links in snapshot order.
    /// </param>
    internal void RestoreGraph(IReadOnlyList<VertexLinks> vertices) =>
        _graph = new HnswIndex(Spec, Snapshot(), vertices);

    private IvfIndex Ivf => _ivf ??= new IvfIndex(_rows.Values, Spec.Clusters);

    private bool _detached;
    private readonly ProbeCount _probes;
    private readonly SearchWidth _width;
    private HnswIndex? _graph;
    private IvfIndex? _ivf;
    private readonly Lock _gate = new();
    private readonly Dictionary<RecordId, VectorRecord> _rows = [];
}
