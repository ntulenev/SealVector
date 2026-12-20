using SealVector.Abstractions.Collections;
using SealVector.Abstractions.Embeddings;
using SealVector.Models.Collections;
using SealVector.Transport;
using SealVector.Transport.Wire;

namespace Playground.Routing.Routes;

/// <summary>
/// Maps collection management and embedding availability to the HTTP API.
/// </summary>
internal static class CollectionRoutes
{
    /// <summary>
    /// Creates the collection route group and registers its child endpoints and the replay label list.
    /// </summary>
    /// <param name="app">
    /// Playground application receiving the routes.
    /// </param>
    internal static void MapCollections(this WebApplication app)
    {
        var api = app.MapGroup("/api/collections");
        api.MapGet("/", (ICollectionService service) => service.List().Select(ToResponse));
        api.MapPut("/{name}", (string name, CollectionDto request, ICollectionService service) =>
        {
            service.Create(new CollectionName(name), CollectionMapping.ToSpec(request));
            return Results.NoContent();
        });
        api.MapDelete("/{name}", (string name, ICollectionService service) =>
            service.Drop(new CollectionName(name)) ? Results.NoContent() : Results.NotFound());
        api.MapGet("/{name}/embedding", (string name, IEmbeddingInfoService service) =>
        {
            var info = service.Describe(new CollectionName(name));
            return new EmbeddingInfo(info.Live, info.Replay);
        });
        app.MapGet("/api/labels", (IEmbeddingInfoService service) => service.Labels);
        api.MapRecords();
        api.MapSearch();
        api.MapAnalysis();
    }

    private static CollectionResponse ToResponse(CollectionSummary collection) =>
        new(collection.Name.Value, CollectionMapping.ToWire(collection.Spec), collection.Count);
}
