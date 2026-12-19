using System.Diagnostics;

namespace SealVector;

/// <summary>Measures candidate recall against identical full precision flat searches.</summary>
public static class Comparison
{
    /// <summary>Runs a parameter sweep on a frozen corpus and fixed queries.</summary>
    /// <param name="spec">Original space and metric.</param>
    /// <param name="rows">Documents shared by all strategies.</param>
    /// <param name="queries">Query coordinates in the same vector space.</param>
    /// <param name="topK">Maximum hits per search.</param>
    public static Measurement[] Run(CollectionSpec spec, IReadOnlyList<VectorRecord> rows,
        IReadOnlyList<float[]> queries, int topK)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(queries);
        ArgumentOutOfRangeException.ThrowIfZero(rows.Count);
        ArgumentOutOfRangeException.ThrowIfZero(queries.Count);
        var baseline = new VectorCollection(spec with { Index = IndexType.Flat });
        baseline.UpsertBatch(rows);
        var truth = Neighbors(baseline, queries, topK);
        var measurements = new List<Measurement>();
        var payload = (long)rows.Count * spec.Space.Dimensions * sizeof(float);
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
        var plans = new (string Name, CollectionSpec Spec)[]
        {
            ("Flat", baseline.Spec),
            ("IVF · p1", ivf with { NProbe = 1 }),
            ("IVF · p2", ivf with { NProbe = PAIR }),
            ("IVF · p8", ivf with { NProbe = CLUSTERS }),
            ("HNSW · 4/24/8", graph),
            ("HNSW · 4/24/32", graph with { EfSearch = WIDE }),
            ("HNSW · 12/24/32", dense with { EfConstruction = BUILD }),
            ("HNSW · 12/64/32", dense)
        };
        foreach (var (name, plan) in plans)
        {
            var start = Stopwatch.GetTimestamp();
            var before = GC.GetAllocatedBytesForCurrentThread();
            var index = new VectorCollection(plan);
            index.UpsertBatch(rows);
            index.Rebuild();
            var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            var duration = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            measurements.Add(Time(name, q => index.SearchVector(q, topK), queries, truth, payload, bytes,
                duration, index.ClusterSizes()));
            if (plan == dense)
            {
                Churn(index, rows, queries, topK, measurements, payload);
            }
        }
        foreach (var precision in Enum.GetValues<Precision>())
        {
            var start = Stopwatch.GetTimestamp();
            var before = GC.GetAllocatedBytesForCurrentThread();
            var index = new PackedIndex(rows, precision, spec.Metric);
            var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            var duration = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            measurements.Add(Time($"Packed · {precision}", q => index.Search(q, topK), queries, truth,
                index.PayloadBytes, bytes, duration, []));
        }
        return measurements.ToArray();
    }

    private static void Churn(VectorCollection index, IReadOnlyList<VectorRecord> rows, IReadOnlyList<float[]> queries,
        int topK, List<Measurement> results, long payload)
    {
        const int STRIDE = 5;
        var before = GC.GetAllocatedBytesForCurrentThread();
        var start = Stopwatch.GetTimestamp();
        for (var i = 0; i < rows.Count; i += STRIDE)
        {
            index.Delete(rows[i].Id);
            index.UpsertVector(rows[i]);
        }
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        var duration = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        var exact = new VectorCollection(index.Spec with { Index = IndexType.Flat });
        exact.UpsertBatch(rows);
        var truth = Neighbors(exact, queries, topK);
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

    private static HashSet<string>[] Neighbors(VectorCollection index, IReadOnlyList<float[]> queries, int k) =>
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
