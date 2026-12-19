using System.Diagnostics;

namespace SealVector;

/// <summary>
/// Coordinates embedding and ranking without depending on HTTP or wire records.
/// </summary>
public sealed class SearchService : ISearchService
{
    /// <summary>
    /// Connects the catalog and text provider.
    /// </summary>
    /// <param name="db">
    /// Application catalog.
    /// </param>
    /// <param name="provider">
    /// Configured text vectorizer.
    /// </param>
    public SearchService(IIndexLookup db, IEmbeddingProvider provider)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(provider);
        _db = db;
        _provider = provider;
    }

    /// <inheritdoc/>
    public Task<SearchResult> SearchAsync(CollectionName name, VectorQuery query, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(query);
        token.ThrowIfCancellationRequested();
        return RankAsync(_db.Open(name), _provider, query, token);
    }

    /// <summary>
    /// Runs the same workflow on an embedded index without a catalog.
    /// </summary>
    /// <param name="collection">
    /// Target index.
    /// </param>
    /// <param name="provider">
    /// Text vectorizer.
    /// </param>
    /// <param name="query">
    /// Validated search request.
    /// </param>
    /// <param name="token">
    /// Cancels provider work.
    /// </param>
    public static async Task<SearchResult> RankAsync(VectorIndex collection, IEmbeddingProvider provider,
        VectorQuery query, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(collection);
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(query);
        token.ThrowIfCancellationRequested();
        if (query.Hybrid && (query.Text is null || query.TopK > MAX_HYBRID_RESULTS))
        {
            throw new ArgumentException("Hybrid search requires text and at most 100 results.");
        }
        var start = Stopwatch.GetTimestamp();
        var batch = query.Text is null ? null
            : await provider.GenerateAsync(collection.Spec.Space, query.Text, token);
        var embedding = batch is null ? TimeSpan.Zero : Stopwatch.GetElapsedTime(start);
        token.ThrowIfCancellationRequested();
        batch?.Validate(collection.Spec.Space, 1);
        start = Stopwatch.GetTimestamp();
        var vector = batch is null ? query.Vector!.Value.AsSpan() : batch.Vectors[0].AsSpan();
        var count = query.Hybrid ? Math.Max(query.TopK, SHORTLIST_SIZE) : query.TopK;
        var hits = collection.SearchVector(vector, count, query.Filter, query.Probes, query.EfSearch);
        var traversal = Stopwatch.GetElapsedTime(start);
        if (query.Hybrid)
        {
            hits = HybridRanking.Rank(query.Text!, hits, collection.Spec.Metric, query.TopK, token);
        }
        var total = query.Hybrid ? Stopwatch.GetElapsedTime(start) : traversal;
        return new SearchResult([.. hits], embedding, total, batch?.InputTokens ?? 0)
        {
            Explanation = query.Explain
                ? new SearchExplanation([.. vector], traversal.TotalMilliseconds, (total - traversal).TotalMilliseconds)
                : null,
            CacheHit = batch is { CacheHit: true }
        };
    }

    private const int SHORTLIST_SIZE = 50;
    private const int MAX_HYBRID_RESULTS = 100;
    private readonly IIndexLookup _db;
    private readonly IEmbeddingProvider _provider;
}
