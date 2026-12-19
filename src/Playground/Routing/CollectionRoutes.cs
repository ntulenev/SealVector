using SealVector;
using SealVector.Client;
using SealVector.Embeddings;

namespace Playground;

/// <summary>
/// HTTP boundary for the embedded catalog and search engine.
/// </summary>
internal static class CollectionRoutes
{
    internal static void MapCollections(this WebApplication app, bool openAiEnabled)
    {
        var api = app.MapGroup("/api/collections");
        api.MapGet("/", (IVectorCatalog db) => db.List()
            .Select(item => new CollectionInfo(item.Name.Value, item.Spec, item.Count)));
        api.MapPut("/{name}", (string name, CollectionSpec spec, IVectorCatalog db) =>
        {
            ArgumentNullException.ThrowIfNull(spec.Space);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(spec.Space.Dimensions, MAX_WIDTH);
            db.Create(new CollectionName(name), spec);
            return Results.NoContent();
        });
        api.MapDelete("/{name}", (string name, IVectorCatalog db) =>
            db.Drop(new CollectionName(name))
                ? Results.NoContent() : Results.NotFound());
        api.MapGet("/{name}/record", (string name, string id, IIndexLookup db) =>
            db.Open(new CollectionName(name)).Get(new RecordId(id)) is { } row
                ? Results.Ok(new Document(row.Id, row.Text, row.Metadata, row.Vector.ToArray())) : Results.NotFound());
        api.MapGet("/{name}/records", (string name, IIndexLookup db) =>
            db.Open(new CollectionName(name)).Snapshot().Select(r => new Document(r.Id, r.Text, r.Metadata)));
        api.MapGet("/{name}/embedding", (string name, IIndexLookup db, ICapturedEmbeddings fixtures) =>
        {
            var space = db.Open(new CollectionName(name)).Spec.Space;
            return new EmbeddingInfo(openAiEnabled && OpenAiOptions.Supports(space), space == fixtures.Space);
        });
        api.MapDelete("/{name}/record", (string name, string id, IIndexLookup db) =>
            db.Open(new CollectionName(name)).Delete(new RecordId(id))
                ? Results.NoContent() : Results.NotFound());
        api.MapPost("/{name}/records", ImportAsync);
        api.MapPost("/{name}/search", SearchAsync);
        api.MapAnalysis();
        app.MapGet("/api/labels", (ICapturedEmbeddings fixtures) => fixtures.Labels);
    }

    private static Task<int> ImportAsync(string name, Document[] rows, IImportService service,
        CancellationToken token) => service.ImportAsync(new CollectionName(name), rows.Select(ToInput), token);

    private static VectorInput ToInput(Document row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return new VectorInput(new RecordId(row.Id), row.Text, row.Metadata, row.Vector);
    }

    private static async Task<SearchResponse> SearchAsync(string name, SearchRequest request, ISearchService service,
        CancellationToken token)
    {
        var query = new VectorQuery(request.Text, request.Vector, request.TopK, request.Filter,
            request.Probes, request.EfSearch)
        { Hybrid = request.Hybrid, Explain = request.Explain };
        var result = await service.SearchAsync(new CollectionName(name), query, token);
        return new SearchResponse(result.Hits.ToArray(), result.Embedding.TotalMilliseconds,
            result.Search.TotalMilliseconds, result.Tokens)
        {
            Explanation = result.Explanation,
            CacheHit = result.CacheHit
        };
    }

    private const int MAX_WIDTH = 8192;
}
