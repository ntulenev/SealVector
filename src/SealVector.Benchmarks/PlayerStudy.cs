using System.Diagnostics;
using System.Globalization;

using SealVector.Models.Analysis;
using SealVector.Models.Collections;
using SealVector.Models.Embeddings;
using SealVector.Models.Search;

namespace SealVector.Benchmarks;

/// <summary>
/// Measures end-to-end search of synthetic player features against a fixed exact reference.
/// </summary>
internal static class PlayerStudy
{
    /// <summary>
    /// Runs the synthetic player benchmark with the requested workload profile.
    /// </summary>
    /// <param name="profile">
    /// Workload profile controlling the synthetic player study.
    /// </param>
    internal static void Run(string profile)
    {
        var (count, width) = Size(profile);
        MeasurePlayers(count, width);
    }

    /// <summary>
    /// Resolves a named workload without allocating its vectors.
    /// </summary>
    /// <param name="profile">
    /// Requested player study size.
    /// </param>
    internal static (int Count, int Width) Size(string profile) =>
        profile switch
        {
            "small" => (SMALL_COUNT, SMALL_WIDTH),
            "medium" => (MEDIUM_COUNT, MEDIUM_WIDTH),
            "large" => (LARGE_COUNT, LARGE_WIDTH),
            "stress" => (STRESS_COUNT, SMALL_WIDTH),
            _ => throw new ArgumentException("Expected small, medium, large or stress.", nameof(profile))
        };

    private static void MeasurePlayers(int count, int width)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var random = new Random(SEED);
        float[] Features()
        {
            var vector = new float[width];
            for (var i = 0; i < width; i++)
            {
                vector[i] = random.NextSingle() - CENTER;
            }
            return vector;
        }
        var players = Enumerable.Range(0, count)
            .Select(i => new VectorRecord($"player-{i}", $"Player {i}", Features())).ToArray();
        var queries = Enumerable.Range(0, QUERY_COUNT).Select(_ => Features()).ToArray();
        var space = new VectorSpace("synthetic-player", width);
        Console.WriteLine("players,width,variant,recallAt5,p50Ms,p95Ms,p99Ms,qps,buildMs,allocatedBytes,payloadBytes");
        var truth = new HashSet<string>[queries.Length];
        foreach (var strategy in new[] { IndexType.Flat, IndexType.Ivf, IndexType.Hnsw })
        {
            Measure(strategy.ToString(), () =>
            {
                var index = new VectorIndex(new(space, Index: strategy, Clusters: PARTITIONS, NProbe: PROBES,
                    M: LINKS, EfConstruction: BUILD_WIDTH, EfSearch: SEARCH_WIDTH));
                index.UpsertBatch(players);
                index.Rebuild();
                return (q => index.SearchVector(q, K), (long)count * width * sizeof(float));
            }, strategy == IndexType.Flat);
        }
        foreach (var precision in Enum.GetValues<Precision>())
        {
            Measure(precision.ToString(), () =>
            {
                var index = new PackedIndex(players, precision, DistanceMetric.Cosine);
                return (q => index.Search(q, K), index.PayloadBytes);
            }, false);
        }

        void Measure(string variant, Func<(Func<float[], Hit[]> Search, long Payload)> build, bool reference)
        {
            GC.Collect();
            var allocated = GC.GetAllocatedBytesForCurrentThread();
            var start = Stopwatch.GetTimestamp();
            var (search, payload) = build();
            var buildTime = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
            foreach (var query in queries.Take(WARMUP))
            {
                _ = search(query);
            }
            var times = new double[queries.Length];
            var matches = 0;
            for (var i = 0; i < queries.Length; i++)
            {
                start = Stopwatch.GetTimestamp();
                var hits = search(queries[i]);
                times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                var ids = hits.Select(hit => hit.Id).ToHashSet(StringComparer.Ordinal);
                if (reference)
                {
                    truth[i] = ids;
                }
                matches += ids.Count(truth[i].Contains);
            }
            Array.Sort(times);
            var recall = matches / (double)(K * queries.Length);
            var qps = TimeSpan.FromSeconds(1).TotalMilliseconds / times.Average();
            Console.WriteLine($"{count},{width},{variant},{recall:F4},{Percentile(MEDIAN):F4}," +
                $"{Percentile(TAIL):F4},{Percentile(EXTREME):F4},{qps:F2},{buildTime:F2},{allocated},{payload}");
            double Percentile(double fraction)
            {
                return times[(int)Math.Ceiling(fraction * times.Length) - 1];
            }
        }
    }

    private const int SMALL_COUNT = 1_000;
    private const int MEDIUM_COUNT = 10_000;
    private const int LARGE_COUNT = 100_000;
    private const int STRESS_COUNT = 1_000_000;
    private const int SMALL_WIDTH = 256;
    private const int MEDIUM_WIDTH = 512;
    private const int LARGE_WIDTH = 1536;
    private const int QUERY_COUNT = 100;
    private const int WARMUP = 5;
    private const int SEED = 101;
    private const int K = 5;
    private const int PARTITIONS = 8;
    private const int PROBES = 2;
    private const int LINKS = 4;
    private const int BUILD_WIDTH = 16;
    private const int SEARCH_WIDTH = 32;
    private const float CENTER = 0.5f;
    private const double MEDIAN = 0.5;
    private const double TAIL = 0.95;
    private const double EXTREME = 0.99;
}
