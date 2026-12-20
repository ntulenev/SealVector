using Playground.Routing.Transport;

using SealVector.Abstractions.Analysis;
using SealVector.Models.Analysis;
using SealVector.Models.Collections;

namespace Playground.Routing.Routes;

/// <summary>
/// Exposes map coordinates and search benchmark measurements.
/// </summary>
internal static class AnalysisRoutes
{
    /// <summary>
    /// Registers projection and benchmark endpoints under the collection group.
    /// </summary>
    /// <param name="api">
    /// Collection route group that supplies the collection name.
    /// </param>
    internal static void MapAnalysis(this RouteGroupBuilder api)
    {
        api.MapGet("/{name}/projection", (string name, ICollectionAnalysis analysis) =>
            analysis.Project(new CollectionName(name)).Select(ToResponse));
        api.MapPost("/{name}/projection", (string name, float[] query, IInteractiveAnalysis analysis) =>
        {
            var result = analysis.ProjectQuery(new CollectionName(name), [.. query]);
            return new ProjectionResponse(ToResponse(result.Query), result.Points.Select(ToResponse).ToArray());
        });
        api.MapGet("/{name}/benchmarks", (string name, ICollectionAnalysis analysis) =>
            analysis.Compare(new CollectionName(name)).Select(row => new MeasurementResponse(row.Variant,
                row.Recall, row.P50Us, row.P95Us, row.PayloadBytes, row.BuildAllocated, row.BuildMs, row.Lists)));
    }

    private static PointResponse ToResponse(MapPoint point) => new(point.Id, point.X, point.Y);
}
