using SealVector.Abstractions.Search;
using SealVector.Models.Collections;
using SealVector.Models.Search;
using SealVector.Transport.Wire;

namespace Playground.Routing.Routes;

/// <summary>
/// Translates HTTP search requests and ranked hits at the API boundary.
/// </summary>
internal static class SearchRoutes
{
    /// <summary>
    /// Registers ranked search under the collection group.
    /// </summary>
    /// <param name="api">
    /// Collection route group that supplies the collection name.
    /// </param>
    internal static void MapSearch(this RouteGroupBuilder api) => api.MapPost("/{name}/search", SearchAsync);

    /// <summary>
    /// Maps a ranked result and any hybrid score components to the HTTP response shape.
    /// </summary>
    /// <param name="hit">
    /// Ranked domain match to expose to the client.
    /// </param>
    internal static HitResponse ToResponse(Hit hit) =>
        new(hit.Id, hit.Text, hit.Metadata, hit.Score, hit.Hybrid is { } evidence
            ? new HybridResponse(evidence.Vector, evidence.Lexical, evidence.Combined) : null);

    private static async Task<RankingResponse> SearchAsync(string name, SearchRequest request, ISearchService service,
        CancellationToken token)
    {
        var query = new VectorQuery(request.Text, request.Vector, request.TopK, request.Filter,
            request.Probes, request.EfSearch)
        { Hybrid = request.Hybrid, Explain = request.Explain };
        var result = await service.SearchAsync(new CollectionName(name), query, token);
        return new RankingResponse(result.Hits.Select(ToResponse).ToArray(), result.Embedding.TotalMilliseconds,
            result.Search.TotalMilliseconds, result.Tokens, result.Explanation is { } trace
                ? new ExplanationResponse(trace.Query, trace.VectorMs, trace.HybridMs) : null, result.CacheHit,
            result.Source.ToString());
    }
}
