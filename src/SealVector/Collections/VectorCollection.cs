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
            return _rows.GetValueOrDefault(id);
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
                _rows[row.Id] = row;
            }
        }
    }

    /// <summary>Embeds and replaces one document. Returns input token usage.</summary>
    /// <param name="provider">Text vectorizer.</param>
    /// <param name="id">Document key.</param>
    /// <param name="text">Label to embed.</param>
    /// <param name="metadata">Optional attributes.</param>
    /// <param name="token">Cancels embedding.</param>
    public async Task<int> UpsertAsync(IEmbeddingProvider provider, string id, string text,
        IReadOnlyDictionary<string, string>? metadata = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        var batch = await provider.GenerateAsync(Spec.Space, text, token);
        UpsertVector(new VectorRecord(id, text, batch.Vectors.Single(), metadata));
        return batch.InputTokens;
    }

    /// <summary>Removes an existing record and reports whether it existed.</summary>
    /// <param name="id">Document key.</param>
    public bool Delete(string id)
    {
        lock (_gate)
        {
            return _rows.Remove(id);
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
        var batch = await provider.GenerateAsync(Spec.Space, query, token);
        return (SearchVector(batch.Vectors.Single(), topK, filter), batch.InputTokens);
    }

    /// <summary>Searches by vector without calling an embedding provider.</summary>
    /// <param name="query">Coordinates in this collection's space.</param>
    /// <param name="topK">Maximum hits.</param>
    /// <param name="filter">All pairs must be present and equal.</param>
    public Hit[] SearchVector(ReadOnlySpan<float> query, int topK, IReadOnlyDictionary<string, string>? filter = null)
    {
        VectorMath.Validate(query, Spec.Space.Dimensions, Spec.Metric);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(topK);
        lock (_gate)
        {
            IEnumerable<VectorRecord> rows = _rows.Values;
            if (filter is { Count: > 0 })
            {
                rows = rows.Where(r => filter.All(p => r.Metadata.TryGetValue(p.Key, out var value)
                    && value == p.Value));
            }
            return FlatIndex.Rank(rows, query, topK, Spec.Metric);
        }
    }

    private readonly Lock _gate = new();
    private readonly Dictionary<string, VectorRecord> _rows = new(StringComparer.Ordinal);
}
