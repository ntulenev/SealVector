using System.Diagnostics;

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
        api.MapGet("/{name}/projection", (string name, IVectorDatabase db) =>
        {
            var rows = db.Open(name).Snapshot();
            CheckSize(rows.Length);
            return Projection.Pca(rows);
        });
        api.MapGet("/{name}/benchmarks", (string name, IVectorDatabase db) =>
        {
            const int QUERY_LIMIT = 32;
            const int TOP = 5;
            var collection = db.Open(name);
            var rows = collection.Snapshot();
            CheckSize(rows.Length);
            return Comparison.Run(collection.Spec, rows,
                rows.Take(QUERY_LIMIT).Select(r => r.Vector.ToArray()).ToArray(),
                TOP);
        });
        app.MapGet("/api/labels", () => SportsSeed.Data.Labels);
    }

    private static async Task<int> ImportAsync(string name, Document[] rows, IVectorDatabase db,
        IEmbeddingProvider provider, CancellationToken token)
    {
        var collection = db.Open(name);
        if (rows.Length == 0 || rows.Any(r => r is null || string.IsNullOrWhiteSpace(r.Id)
            || r.Text is null || (r.Vector is null && string.IsNullOrWhiteSpace(r.Text))))
        {
            throw new ArgumentException("Every document requires an id and text.");
        }
        var names = rows.Where(r => r.Vector is null).Select(r => r.Text).ToArray();
        var batch = names.Length == 0 ? new EmbeddingBatch([], 0)
            : await provider.GenerateBatchAsync(collection.Spec.Space, names, token);
        var index = 0;
        collection.UpsertBatch(rows.Select(r =>
            new VectorRecord(r.Id, r.Text, r.Vector ?? batch.Vectors[index++], r.Metadata)));
        return batch.InputTokens;
    }

    private static async Task<SearchResponse> SearchAsync(string name, SearchRequest request, IVectorDatabase db,
        IEmbeddingProvider provider, CancellationToken token)
    {
        var collection = db.Open(name);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(request.TopK);
        if ((request.Text is null) == (request.Vector is null))
        {
            throw new ArgumentException("Supply exactly one of text or vector.");
        }
        var timer = Stopwatch.StartNew();
        var batch = request.Text is null ? null
            : await provider.GenerateAsync(collection.Spec.Space, request.Text, token);
        var embedding = batch is null ? 0 : timer.Elapsed.TotalMilliseconds;
        var query = batch?.Vectors.Single() ?? request.Vector!;
        timer.Restart();
        var hits = collection.SearchVector(query, request.TopK, request.Filter, request.Probes, request.EfSearch);
        return new SearchResponse(hits, embedding, timer.Elapsed.TotalMilliseconds, batch?.InputTokens ?? 0);
    }

    private static void CheckSize(int count)
    {
        const int LIMIT = 2000;
        if (count is 0 or > LIMIT)
        {
            throw new ArgumentException("Interactive analysis requires 1 to 2000 records.");
        }
    }

    private const int MAX_WIDTH = 8192;
}
