using SealVector;

namespace Playground;

/// <summary>Bounds interactive analysis to small collections.</summary>
internal static class AnalysisRoutes
{
    internal static void MapAnalysis(this RouteGroupBuilder api)
    {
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
            var queries = rows.Take(QUERY_LIMIT).Select(r => r.Vector.ToArray()).ToArray();
            return Comparison.Run(collection.Spec, rows, queries, TOP);
        });
    }

    private static void CheckSize(int count)
    {
        const int LIMIT = 2000;
        if (count is 0 or > LIMIT)
        {
            throw new ArgumentException("Interactive analysis requires 1 to 2000 records.");
        }
    }
}
