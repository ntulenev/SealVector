using System.Diagnostics;

using SealVector.Models.Collections;
using SealVector.Models.Search;

namespace SealVector.Models.Analysis;

/// <summary>
/// Measures candidate recall against identical full precision flat searches.
/// </summary>
public static class Comparison
{
    /// <summary>
    /// Runs a parameter sweep on a frozen corpus and fixed queries.
    /// </summary>
    /// <param name="spec">
    /// Original space and metric.
    /// </param>
    /// <param name="rows">
    /// Documents shared by all strategies.
    /// </param>
    /// <param name="queries">
    /// Query coordinates in the same vector space.
    /// </param>
    /// <param name="topK">
    /// Maximum hits per search.
    /// </param>
    public static Measurement[] Run(CollectionSpec spec, IReadOnlyList<VectorRecord> rows,
        IReadOnlyList<float[]> queries, int topK)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(queries);
        ArgumentOutOfRangeException.ThrowIfZero(rows.Count);
        ArgumentOutOfRangeException.ThrowIfZero(queries.Count);
        var baseline = new VectorIndex(spec with { Index = IndexType.Flat });
        baseline.UpsertBatch(rows);
        // Apply the collection's last-write-wins policy before building any measured index.
        var active = baseline.Snapshot();
        var truth = Neighbors(baseline, queries, topK);
        var measurements = new List<Measurement>();
        var payload = (long)active.Length * spec.Space.Dimensions * sizeof(float);
        foreach (var (plan, measureChurn) in Plans(baseline.Spec))
        {
            var start = Stopwatch.GetTimestamp();
            var before = GC.GetAllocatedBytesForCurrentThread();
            var index = new VectorIndex(plan);
            index.UpsertBatch(active);
            index.Rebuild();
            var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            var duration = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            measurements.Add(Time(Describe(plan), q => index.SearchVector(q, topK), queries, truth,
                payload, bytes, duration, index.ClusterSizes()));
            if (measureChurn)
            {
                Churn(index, active, queries, topK, truth, measurements, payload);
            }
        }
        var supportsHalf = active.All(row => FitsHalf(row, spec.Metric));
        foreach (var precision in Enum.GetValues<Precision>())
        {
            if (precision == Precision.Half && !supportsHalf)
            {
                continue;
            }
            var start = Stopwatch.GetTimestamp();
            var before = GC.GetAllocatedBytesForCurrentThread();
            var index = new PackedIndex(active, precision, spec.Metric);
            var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            var duration = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            measurements.Add(Time($"Packed · {precision}", q => index.Search(q, topK), queries, truth,
                index.PayloadBytes, bytes, duration, []));
        }
        return measurements.ToArray();
    }

    private static bool FitsHalf(VectorRecord row, DistanceMetric metric)
    {
        var nonzero = false;
        foreach (var coordinate in row.Vector)
        {
            var half = (Half)coordinate;
            if (!Half.IsFinite(half))
            {
                return false;
            }
            nonzero |= half != Half.Zero;
        }
        return nonzero || metric != DistanceMetric.Cosine;
    }

    private static IEnumerable<(CollectionSpec Spec, bool MeasureChurn)> Plans(CollectionSpec spec)
    {
        const int CLUSTERS = 8;
        const int PAIR = 2;
        const int NARROW = 8;
        const int WIDE = 32;
        const int LINKS = 4;
        const int MORE_LINKS = 12;
        const int BUILD = 24;
        const int DEEP_BUILD = 64;
        var ivf = spec with { Index = IndexType.Ivf, Clusters = CLUSTERS };
        var graph = spec with { Index = IndexType.Hnsw, M = LINKS, EfConstruction = BUILD, EfSearch = NARROW };
        var dense = graph with { M = MORE_LINKS, EfConstruction = DEEP_BUILD, EfSearch = WIDE };
        yield return (spec, false);
        yield return (ivf with { NProbe = 1 }, false);
        yield return (ivf with { NProbe = PAIR }, false);
        yield return (ivf with { NProbe = CLUSTERS }, false);
        yield return (graph, false);
        yield return (graph with { EfSearch = WIDE }, false);
        yield return (dense with { EfConstruction = BUILD }, false);
        yield return (dense, true);
    }

    private static string Describe(CollectionSpec spec) => spec.Index switch
    {
        IndexType.Ivf => $"IVF · p{spec.NProbe}",
        IndexType.Hnsw => $"HNSW · {spec.M}/{spec.EfConstruction}/{spec.EfSearch}",
        _ => "Flat"
    };

    private static void Churn(VectorIndex index, IReadOnlyList<VectorRecord> rows, IReadOnlyList<float[]> queries,
        int topK, HashSet<string>[] truth, List<Measurement> results, long payload)
    {
        const int STRIDE = 5;
        var before = GC.GetAllocatedBytesForCurrentThread();
        var start = Stopwatch.GetTimestamp();
        for (var i = 0; i < rows.Count; i += STRIDE)
        {
            index.Delete(rows[i].Key);
            index.UpsertVector(rows[i]);
        }
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        var duration = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        results.Add(Time("HNSW · churn", q => index.SearchVector(q, topK), queries, truth,
            payload, bytes, duration, []));
        before = GC.GetAllocatedBytesForCurrentThread();
        start = Stopwatch.GetTimestamp();
        index.Rebuild();
        bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        duration = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        results.Add(Time("HNSW · rebuilt", q => index.SearchVector(q, topK), queries, truth,
            payload, bytes, duration, []));
    }

    private static HashSet<string>[] Neighbors(VectorIndex index, IReadOnlyList<float[]> queries, int k) =>
        queries.Select(q => index.SearchVector(q, k).Select(h => h.Id).ToHashSet()).ToArray();

    private static Measurement Time(string name, Func<float[], Hit[]> search, IReadOnlyList<float[]> queries,
        HashSet<string>[] truth, long payload, long allocated, double build, int[] lists)
    {
        const int REPEATS = 5;
        const double MEDIAN = 0.5;
        const double TAIL = 0.95;
        var times = new double[queries.Count * REPEATS];
        var total = 0d;
        foreach (var query in queries)
        {
            _ = search(query);
        }
        for (var i = 0; i < times.Length; i++)
        {
            var j = i % queries.Count;
            var start = Stopwatch.GetTimestamp();
            var hits = search(queries[j]);
            times[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
            total += hits.Count(h => truth[j].Contains(h.Id)) / (double)truth[j].Count;
        }
        Array.Sort(times);
        return new Measurement(name, total / times.Length, times[(int)(times.Length * MEDIAN)],
            times[(int)(times.Length * TAIL)], payload, allocated, build, lists);
    }
}
