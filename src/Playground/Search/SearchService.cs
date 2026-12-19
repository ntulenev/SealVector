using System.Diagnostics;

using SealVector;

namespace Playground;

/// <summary>Coordinates embedding and ranking without depending on HTTP or wire records.</summary>
internal sealed class SearchService : ISearchService
{
    /// <summary>Connects the catalog and text provider.</summary>
    /// <param name="db">Application catalog.</param>
    /// <param name="provider">Configured text vectorizer.</param>
    public SearchService(IVectorDatabase db, IEmbeddingProvider provider)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(provider);
        _db = db;
        _provider = provider;
    }

    /// <inheritdoc/>
    public async Task<SearchResult> SearchAsync(CollectionName name, Query query, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(query);
        token.ThrowIfCancellationRequested();
        var collection = _db.Open(name.Value);
        var start = Stopwatch.GetTimestamp();
        var batch = query.Text is null ? null
            : await _provider.GenerateAsync(collection.Spec.Space, query.Text, token);
        var embedding = batch is null ? TimeSpan.Zero : Stopwatch.GetElapsedTime(start);
        token.ThrowIfCancellationRequested();
        batch?.Validate(collection.Spec.Space, 1);
        start = Stopwatch.GetTimestamp();
        var vector = batch is null ? query.Vector!.Value.AsSpan() : batch.Vectors[0].AsSpan();
        var hits = collection.SearchVector(vector, query.TopK, query.Filter, query.Probes, query.EfSearch);
        return new SearchResult(hits, embedding, Stopwatch.GetElapsedTime(start), batch?.InputTokens ?? 0);
    }

    private readonly IVectorDatabase _db;
    private readonly IEmbeddingProvider _provider;
}
