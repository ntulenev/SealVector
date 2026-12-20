using System.Diagnostics;
using System.Diagnostics.Metrics;

using SealVector.Abstractions.Search;
using SealVector.Models.Collections;
using SealVector.Models.Search;

namespace Playground.Hosting;

/// <summary>
/// Measures the web search workflow without recording labels, identifiers or filters.
/// </summary>
internal sealed class MeasuredSearch : ISearchService
{
    /// <summary>
    /// Decorates the search service owned by the current web host.
    /// </summary>
    /// <param name="engine">
    /// Search workflow without instrumentation.
    /// </param>
    /// <param name="logger">
    /// Structured host logger.
    /// </param>
    public MeasuredSearch([FromKeyedServices(ENGINE)] ISearchService engine, ILogger<MeasuredSearch> logger)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(logger);
        _engine = engine;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<SearchResult> SearchAsync(CollectionName name, VectorQuery query, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(query);
        var mode = query.Hybrid ? HYBRID : VECTOR;
        using var activity = _source.StartActivity(OPERATION);
        activity?.SetTag(MODE, mode);
        var tag = new KeyValuePair<string, object?>(MODE, mode);
        try
        {
            var result = await _engine.SearchAsync(name, query, token);
            var embedding = result.Embedding.TotalMilliseconds;
            var ranking = result.Search.TotalMilliseconds;
            _embedding.Record(embedding, tag);
            _ranking.Record(ranking, tag);
            _tokens.Add(result.Tokens, tag);
            _queries.Add(1, tag, new KeyValuePair<string, object?>(CACHE_HIT, result.CacheHit));
            activity?.SetTag(CACHE_HIT, result.CacheHit);
            _logger.LogInformation("Search {Mode} returned {Count} hits in {EmbeddingMs} ms embedding and " +
                "{RankingMs} ms ranking with {InputTokens} tokens and cache hit {CacheHit}",
                mode, result.Hits.Length, embedding, ranking, result.Tokens, result.CacheHit);
            return result;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            _canceled.Add(1, tag);
            throw;
        }
        catch (Exception)
        {
            activity?.SetStatus(ActivityStatusCode.Error);
            _errors.Add(1, tag);
            throw;
        }
    }

    /// <summary>
    /// Identifies the undecorated search service used by the telemetry wrapper.
    /// </summary>
    internal const string ENGINE = "search-engine";

    /// <summary>
    /// Names the activity source and meter for Playground searches.
    /// </summary>
    internal const string SOURCE = "SealVector.Playground";
    private const string OPERATION = "sealvector.search";
    private const string MODE = "search.mode";
    private const string CACHE_HIT = "cache.hit";
    private const string HYBRID = "hybrid";
    private const string VECTOR = "vector";
    private const string MILLISECONDS = "ms";
    private static readonly ActivitySource _source = new(SOURCE);
    private static readonly Meter _meter = new(SOURCE);
    private static readonly Histogram<double> _embedding = _meter.CreateHistogram<double>(
        "sealvector.embedding.duration", MILLISECONDS);
    private static readonly Histogram<double> _ranking = _meter.CreateHistogram<double>(
        "sealvector.ranking.duration", MILLISECONDS);
    private static readonly Counter<long> _queries = _meter.CreateCounter<long>("sealvector.search.completed");
    private static readonly Counter<long> _errors = _meter.CreateCounter<long>("sealvector.search.failed");
    private static readonly Counter<long> _canceled = _meter.CreateCounter<long>("sealvector.search.canceled");
    private static readonly Counter<long> _tokens = _meter.CreateCounter<long>("sealvector.search.input_tokens");
    private readonly ISearchService _engine;
    private readonly ILogger<MeasuredSearch> _logger;
}
