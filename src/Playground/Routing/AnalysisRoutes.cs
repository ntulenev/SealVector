using SealVector;

namespace Playground;

/// <summary>Maps interactive analysis requests to the shared application service.</summary>
internal static class AnalysisRoutes
{
    internal static void MapAnalysis(this RouteGroupBuilder api)
    {
        api.MapGet("/{name}/projection", (string name, ICollectionAnalysis analysis) =>
            analysis.Project(new CollectionName(name)));
        api.MapGet("/{name}/benchmarks", (string name, ICollectionAnalysis analysis) =>
            analysis.Compare(new CollectionName(name)));
    }
}
