using System.Collections.Immutable;

using SealVector.Abstractions.Embeddings;
using SealVector.Logic.Collections;
using SealVector.Logic.Search;
using SealVector.Models.Collections;
using SealVector.Models.Search;

namespace SealVector.Collections;

/// <summary>
/// Embedded entry point for a single index and its text operations.
/// </summary>
public sealed class VectorCollection
{
    /// <summary>
    /// Creates an empty collection.
    /// </summary>
    /// <param name="spec">
    /// Fixed vector space and search settings.
    /// </param>
    public VectorCollection(CollectionSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        Index = new VectorIndex(spec);
    }

    /// <summary>
    /// Wraps an existing index for use through the embedded collection API.
    /// </summary>
    /// <param name="index">
    /// Index that will own the records and search operations.
    /// </param>
    internal VectorCollection(VectorIndex index)
    {
        ArgumentNullException.ThrowIfNull(index);
        Index = index;
    }

    /// <summary>
    /// Gets the index that owns this collection's records and search state.
    /// </summary>
    internal VectorIndex Index { get; }

    /// <summary>
    /// Gets immutable collection settings.
    /// </summary>
    public CollectionSpec Spec => Index.Spec;

    /// <summary>
    /// Gets the number of active records.
    /// </summary>
    public int Count => Index.Count;

    /// <summary>
    /// Returns a stable snapshot of all active records.
    /// </summary>
    public ImmutableArray<VectorRecord> Snapshot() => Index.Snapshot();

    /// <summary>
    /// Looks up a document by its ordinal key.
    /// </summary>
    /// <param name="id">
    /// Document identifier.
    /// </param>
    public VectorRecord? Get(string id) => Index.Get(new RecordId(id));

    /// <summary>
    /// Replaces the complete document with this key.
    /// </summary>
    /// <param name="row">
    /// Validated document in this collection's vector space.
    /// </param>
    public void UpsertVector(VectorRecord row) => Index.UpsertVector(row);

    /// <summary>
    /// Validates an entire import before applying any changes.
    /// </summary>
    /// <param name="rows">
    /// Documents in write order. The last duplicate wins.
    /// </param>
    public void UpsertBatch(IEnumerable<VectorRecord> rows) => Index.UpsertBatch(rows);

    /// <summary>
    /// Embeds and replaces one document. Returns input token usage.
    /// </summary>
    /// <param name="provider">
    /// Text vectorizer.
    /// </param>
    /// <param name="id">
    /// Document key.
    /// </param>
    /// <param name="text">
    /// Label to embed.
    /// </param>
    /// <param name="metadata">
    /// Optional attributes.
    /// </param>
    /// <param name="token">
    /// Cancels embedding.
    /// </param>
    public Task<int> UpsertAsync(IEmbeddingProvider provider, string id, string text,
        IReadOnlyDictionary<string, string>? metadata = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(provider);
        return UpsertBatchAsync(provider, [new VectorInput(new RecordId(id), text, metadata)], token);
    }

    /// <summary>
    /// Validates an import, embeds only missing vectors and commits all rows together.
    /// </summary>
    /// <param name="provider">
    /// Vectorizer for text-only inputs.
    /// </param>
    /// <param name="inputs">
    /// Nonempty batch in write order.
    /// </param>
    /// <param name="token">
    /// Cancels outstanding embedding work.
    /// </param>
    public Task<int> UpsertBatchAsync(IEmbeddingProvider provider, IEnumerable<VectorInput> inputs,
        CancellationToken token = default)
    {
        return VectorImport.ApplyAsync(Index, provider, inputs, token);
    }

    /// <summary>
    /// Removes an existing record and reports whether it existed.
    /// </summary>
    /// <param name="id">
    /// Document key.
    /// </param>
    public bool Delete(string id) => Index.Delete(new RecordId(id));

    /// <summary>
    /// Embeds a text query and returns ranked matches with usage.
    /// </summary>
    /// <param name="provider">
    /// Text vectorizer.
    /// </param>
    /// <param name="query">
    /// Search text.
    /// </param>
    /// <param name="topK">
    /// Maximum hits.
    /// </param>
    /// <param name="filter">
    /// Required attribute pairs.
    /// </param>
    /// <param name="token">
    /// Cancels embedding.
    /// </param>
    public async Task<(Hit[] Hits, int Tokens)> SearchAsync(IEmbeddingProvider provider, string query, int topK,
        IReadOnlyDictionary<string, string>? filter = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        var request = new VectorQuery(query, null, topK, filter);
        var result = await SearchService.RankAsync(Index, provider, request, token);
        return (result.Hits.ToArray(), result.Tokens);
    }

    /// <summary>
    /// Builds or rebuilds derived search data from current records.
    /// </summary>
    public void Rebuild() => Index.Rebuild();

    /// <summary>
    /// Returns observed sizes of the trained inverted lists.
    /// </summary>
    public int[] ClusterSizes() => Index.ClusterSizes();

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
        IReadOnlyDictionary<string, string>? filter = null, int? probes = null, int? efSearch = null) =>
        Index.SearchVector(query, topK, filter, probes, efSearch);
}
