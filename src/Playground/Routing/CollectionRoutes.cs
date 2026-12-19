using SealVector;
using SealVector.Client;

namespace Playground;

/// <summary>HTTP boundary for the embedded catalog and search engine.</summary>
internal static class CollectionRoutes
{
    internal static void MapCollections(this WebApplication app)
    {
        var api = app.MapGroup("/api/collections");
        api.MapGet("/", (IVectorDatabase db) => db.Names().Select(name =>
        {
            var collection = db.Open(name);
            return new CollectionInfo(name, collection.Spec, collection.Count);
        }));
        api.MapPut("/{name}", (string name, CollectionSpec spec, IVectorDatabase db) =>
        {
            ArgumentNullException.ThrowIfNull(spec.Space);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(spec.Space.Dimensions, MAX_WIDTH);
            db.Create(name, spec);
            return Results.NoContent();
        });
        api.MapDelete("/{name}", (string name, IVectorDatabase db) =>
            db.Drop(name) ? Results.NoContent() : Results.NotFound());
        api.MapGet("/{name}/record", (string name, string id, IVectorDatabase db) =>
            db.Open(name).Get(id) is { } row
                ? Results.Ok(new Document(row.Id, row.Text, row.Metadata, row.Vector.ToArray())) : Results.NotFound());
        api.MapGet("/{name}/records", (string name, IVectorDatabase db) =>
            db.Open(name).Snapshot().Select(r => new Document(r.Id, r.Text, r.Metadata)));
        api.MapDelete("/{name}/record", (string name, string id, IVectorDatabase db) =>
            db.Open(name).Delete(id) ? Results.NoContent() : Results.NotFound());
        api.MapPost("/{name}/records", ImportAsync);
        api.MapPost("/{name}/search", SearchAsync);
        api.MapAnalysis();
        app.MapGet("/api/labels", (ISportsFixtures fixtures) => fixtures.Labels);
    }

    private static Task<int> ImportAsync(string name, Document[] rows, IVectorDatabase db,
        IEmbeddingProvider provider, CancellationToken token) =>
        db.Open(name).UpsertBatchAsync(provider, rows.Select(ToInput), token);

    private static VectorInput ToInput(Document row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return new VectorInput(new RecordId(row.Id), row.Text, row.Metadata, row.Vector);
    }

    private static async Task<SearchResponse> SearchAsync(string name, SearchRequest request, ISearchService service,
        CancellationToken token)
    {
        var query = new Query(request.Text, request.Vector, request.TopK, request.Filter,
            request.Probes, request.EfSearch);
        var result = await service.SearchAsync(new CollectionName(name), query, token);
        return new SearchResponse(result.Hits, result.Embedding.TotalMilliseconds, result.Search.TotalMilliseconds,
            result.Tokens);
    }

    private const int MAX_WIDTH = 8192;
}
