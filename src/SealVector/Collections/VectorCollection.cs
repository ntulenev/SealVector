using System.Collections.Immutable;

namespace SealVector;

/// <summary>Owns one vector space and serializes access to its mutable index.</summary>
public sealed class VectorCollection
{
    /// <summary>Creates an empty collection.</summary>
    /// <param name="spec">Fixed vector space and search settings.</param>
    public VectorCollection(CollectionSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        spec.Validate();
        Spec = spec;
    }

    /// <summary>Gets immutable collection settings.</summary>
    public CollectionSpec Spec { get; }

    /// <summary>Gets the number of active records.</summary>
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

    /// <summary>Returns a stable snapshot of all active records.</summary>
    public ImmutableArray<VectorRecord> Snapshot()
    {
        lock (_gate)
        {
            return [.. _rows.Values];
        }
    }

    /// <summary>Looks up a document by its ordinal key.</summary>
    /// <param name="id">Document identifier.</param>
    public VectorRecord? Get(string id)
    {
        lock (_gate)
        {
            return _rows.GetValueOrDefault(new RecordId(id));
        }
    }

    /// <summary>Replaces the complete document with this key.</summary>
    /// <param name="row">Validated document in this collection's vector space.</param>
    public void UpsertVector(VectorRecord row) => UpsertBatch([row]);

    /// <summary>Validates an entire import before applying any changes.</summary>
    /// <param name="rows">Documents in write order. The last duplicate wins.</param>
    public void UpsertBatch(IEnumerable<VectorRecord> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var batch = rows.ToArray();
        foreach (var row in batch)
        {
            ArgumentNullException.ThrowIfNull(row);
            VectorMath.Validate(row.Vector.AsSpan(), Spec.Space.Dimensions, Spec.Metric);
        }
        lock (_gate)
        {
            foreach (var row in batch)
            {
                _ivf = null;
                _graph?.Insert(row);
                _rows[row.Key] = row;
            }
        }
    }

    /// <summary>Embeds and replaces one document. Returns input token usage.</summary>
    /// <param name="provider">Text vectorizer.</param>
    /// <param name="id">Document key.</param>
    /// <param name="text">Label to embed.</param>
    /// <param name="metadata">Optional attributes.</param>
    /// <param name="token">Cancels embedding.</param>
    public Task<int> UpsertAsync(IEmbeddingProvider provider, string id, string text,
        IReadOnlyDictionary<string, string>? metadata = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(provider);
        return UpsertBatchAsync(provider, [new VectorInput(new RecordId(id), text, metadata)], token);
    }

    /// <summary>Validates an import, embeds only missing vectors and commits all rows together.</summary>
    /// <param name="provider">Vectorizer for text-only inputs.</param>
    /// <param name="inputs">Nonempty batch in write order.</param>
    /// <param name="token">Cancels outstanding embedding work.</param>
    public Task<int> UpsertBatchAsync(IEmbeddingProvider provider, IEnumerable<VectorInput> inputs,
        CancellationToken token = default)
    {
        return VectorImport.ApplyAsync(this, provider, inputs, token);
    }

    /// <summary>Removes an existing record and reports whether it existed.</summary>
    /// <param name="id">Document key.</param>
    public bool Delete(string id)
    {
        lock (_gate)
        {
            _ivf = null;
            var key = new RecordId(id);
            _graph?.Delete(key);
            return _rows.Remove(key);
        }
    }

    /// <summary>Embeds a text query and returns ranked matches with usage.</summary>
    /// <param name="provider">Text vectorizer.</param>
    /// <param name="query">Search text.</param>
    /// <param name="topK">Maximum hits.</param>
    /// <param name="filter">Required attribute pairs.</param>
    /// <param name="token">Cancels embedding.</param>
    public async Task<(Hit[] Hits, int Tokens)> SearchAsync(IEmbeddingProvider provider, string query, int topK,
        IReadOnlyDictionary<string, string>? filter = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(topK);
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        token.ThrowIfCancellationRequested();
        var attributes = filter?.ToImmutableDictionary(StringComparer.Ordinal);
        var batch = await provider.GenerateAsync(Spec.Space, query, token);
        token.ThrowIfCancellationRequested();
        batch.Validate(Spec.Space, 1);
        return (SearchVector(batch.Vectors[0], topK, attributes), batch.InputTokens);
    }

    /// <summary>Builds or rebuilds derived search data from current records.</summary>
    public void Rebuild()
    {
        lock (_gate)
        {
            _graph = Spec.Index == IndexType.Hnsw ? new HnswIndex(Spec, _rows.Values) : null;
            _ivf = Spec.Index == IndexType.Ivf ? new IvfIndex(_rows.Values, Spec.Clusters) : null;
        }
    }

    /// <summary>Returns observed sizes of the trained inverted lists.</summary>
    public int[] ClusterSizes()
    {
        lock (_gate)
        {
            return Spec.Index == IndexType.Ivf ? Ivf.Sizes : [];
        }
    }

    /// <summary>Searches by vector without calling an embedding provider.</summary>
    /// <param name="query">Coordinates in this collection's space.</param>
    /// <param name="topK">Maximum hits.</param>
    /// <param name="filter">All pairs must be present and equal.</param>
    /// <param name="probes">Optional number of nearest IVF partitions to search.</param>
    /// <param name="efSearch">Optional width of the HNSW candidate set.</param>
    public Hit[] SearchVector(ReadOnlySpan<float> query, int topK,
        IReadOnlyDictionary<string, string>? filter = null, int? probes = null, int? efSearch = null)
    {
        VectorMath.Validate(query, Spec.Space.Dimensions, Spec.Metric);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(topK);
        lock (_gate)
        {
            var nprobe = probes ?? Spec.NProbe;
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(nprobe);
            var width = efSearch ?? Spec.EfSearch;
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
            IEnumerable<VectorRecord> rows = Spec.Index switch
            {
                IndexType.Ivf => Ivf.Probe(query, nprobe),
                IndexType.Hnsw => (_graph ??= new HnswIndex(Spec, _rows.Values)).Probe(query, Math.Max(width, topK)),
                _ => _rows.Values
            };
            var hits = FlatIndex.Rank(ApplyFilter(rows, filter), query, topK, Spec.Metric);
            if (Spec.Index == IndexType.Hnsw && hits.Length < Math.Min(topK, _rows.Count))
            {
                // A narrow frontier can be exhausted by tombstones or filter conflicts.
                return FlatIndex.Rank(ApplyFilter(_rows.Values, filter), query, topK, Spec.Metric);
            }
            return hits;
        }
    }

    private static IEnumerable<VectorRecord> ApplyFilter(IEnumerable<VectorRecord> rows,
        IReadOnlyDictionary<string, string>? filter) =>
        filter is not { Count: > 0 } ? rows
            : rows.Where(r => filter.All(p => r.Metadata.TryGetValue(p.Key, out var value) && value == p.Value));

    internal void RestoreIndex(BinaryReader reader)
    {
        var rows = Snapshot();
        if (Spec.Index == IndexType.Ivf)
        {
            _ivf = new IvfIndex(Spec, rows, reader);
        }
        else if (Spec.Index == IndexType.Hnsw)
        {
            _graph = new HnswIndex(Spec, rows, reader);
        }
    }

    private IvfIndex Ivf => _ivf ??= new IvfIndex(_rows.Values, Spec.Clusters);

    private HnswIndex? _graph;
    private IvfIndex? _ivf;
    private readonly Lock _gate = new();
    private readonly Dictionary<RecordId, VectorRecord> _rows = [];
}
