using Playground.Routing.Transport;

using SealVector;
using SealVector.Client;
namespace Playground.Routing;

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
            ArgumentNullException.ThrowIfNull(request.Space);
            var space = new VectorSpace(request.Space.Model, request.Space.Dimensions);
            var spec = new CollectionSpec(space, (DistanceMetric)request.Metric, (IndexType)request.Index,
                request.Clusters, request.NProbe, request.M, request.EfConstruction, request.EfSearch);
            service.Create(new CollectionName(name), spec);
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

    private static CollectionResponse ToResponse(CollectionSummary collection)
    {
        var spec = collection.Spec;
        var space = new SpaceDto(spec.Space.Model, spec.Space.Dimensions);
        return new CollectionResponse(collection.Name.Value, new CollectionDto(space, (int)spec.Metric,
            (int)spec.Index, spec.Clusters, spec.NProbe, spec.M, spec.EfConstruction, spec.EfSearch), collection.Count);
    }
}
