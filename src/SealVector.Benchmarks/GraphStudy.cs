using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;

using SealVector.Models.Collections;
using SealVector.Models.Embeddings;
using SealVector.Models.Search;

namespace SealVector.Benchmarks;

/// <summary>
/// Replays the same held-out queries across graph settings and exports the inputs for FAISS.
/// </summary>
internal static class GraphStudy
{
    /// <summary>
    /// Benchmarks graph recall and latency against exact rankings for a selected data set.
    /// </summary>
    /// <param name="dataset">
    /// Data set to use for graph construction and queries.
    /// </param>
    internal static void Run(string dataset)
    {
        var workload = Workload(dataset);
        if (workload.FullSweep)
        {
            Directory.CreateDirectory("artifacts");
            using var output = File.Create($"artifacts/{dataset}.bin");
            Run(workload, output);
            return;
        }
        Run(workload, Stream.Null);
    }

    /// <summary>
    /// Resolves graph dimensions without allocating a large index.
    /// </summary>
    /// <param name="dataset">
    /// Replay or synthetic dataset name.
    /// </param>
    internal static GraphWorkload Workload(string dataset) => dataset switch
    {
        "sports" => new(dataset, 0, 0, true),
        "medium" => new(dataset, MEDIUM, DIMENSIONS, true),
        "stress" => new(dataset, MILLION, COMPACT, false),
        _ => throw new ArgumentException("Expected sports, medium or stress.", nameof(dataset))
    };

    /// <summary>
    /// Runs a graph study and optionally exports the reference vectors.
    /// </summary>
    /// <param name="workload">
    /// Data source and sweep settings.
    /// </param>
    /// <param name="output">
    /// Caller-owned destination for the reference vectors.
    /// </param>
    internal static void Run(GraphWorkload workload, Stream output)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var dataset = workload.Name;
        var (players, queries) = workload.Count == 0 ? Replay() : Generate(workload.Count, workload.Width);
        var rows = players.Select((vector, i) => new VectorRecord($"player-{i}", $"Player {i}", vector)).ToArray();
        var space = new VectorSpace(dataset, players[0].Length);
        var limit = new ResultLimit(K);
        var truth = queries.Select(q => FlatIndex.Rank(rows, q, limit, DistanceMetric.Cosine)
            .Select(h => h.Id).ToHashSet()).ToArray();
        if (workload.FullSweep)
        {
            using var writer = new BinaryWriter(output, System.Text.Encoding.UTF8, leaveOpen: true);
            writer.Write(rows.Length);
            writer.Write(queries.Length);
            writer.Write(space.Dimensions);
            foreach (var vector in players.Concat(queries))
            {
                writer.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(vector.AsSpan()));
            }
        }
        Console.WriteLine("dataset,m,construction,search,reachable,recallAt5,p50Ms,p95Ms,buildMs");
        foreach (var (degree, construction) in _settings)
        {
            var start = Stopwatch.GetTimestamp();
            var spec = new CollectionSpec(space, Index: IndexType.Hnsw, M: degree, EfConstruction: construction);
            var graph = new HnswIndex(spec, rows);
            var build = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            var reachable = graph.Probe(queries[0], new SearchWidth(rows.Length)).Count();
            foreach (var width in _widths)
            {
                var frontier = new SearchWidth(width);
                var times = new double[queries.Length];
                var matches = 0;
                foreach (var query in queries.Take(WARMUP))
                {
                    _ = graph.Probe(query, frontier);
                }
                for (var i = 0; i < queries.Length; i++)
                {
                    start = Stopwatch.GetTimestamp();
                    var hits = graph.Probe(queries[i], frontier).Take(K).ToArray();
                    times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    matches += hits.Count(hit => truth[i].Contains(hit.Id));
                }
                Array.Sort(times);
                var recall = matches / (double)(queries.Length * K);
                var median = times[(times.Length - 1) / 2];
                var tail = times[(int)Math.Ceiling(times.Length * P95) - 1];
                Console.WriteLine($"{dataset},{degree},{construction},{width},{reachable},{recall:F4}," +
                    $"{median:F4},{tail:F4},{build:F2}");
            }
            if (!workload.FullSweep)
            {
                break;
            }
        }
    }

    private static (float[][] Rows, float[][] Queries) Replay()
    {
        const string FILE = "sports.json.gz";
        using var resource = typeof(GraphStudy).Assembly.GetManifestResourceStream(FILE)!;
        using var stream = new GZipStream(resource, CompressionMode.Decompress);
        using var document = JsonDocument.Parse(stream);
        var vectors = document.RootElement.GetProperty("batch").GetProperty("vectors").Deserialize<float[][]>()!;
        return (vectors[..TEAMS], vectors[ROSTER..]);
    }

    private static (float[][] Rows, float[][] Queries) Generate(int count, int width)
    {
        var random = new Random(SEED);
        float[] Features(int index)
        {
            return Enumerable.Range(0, width).Select(_ => random.NextSingle() - CENTER).ToArray();
        }
        return (Enumerable.Range(0, count).Select(Features).ToArray(),
            Enumerable.Range(0, QUERIES).Select(Features).ToArray());
    }

    private const int K = 5;
    private const int WARMUP = 5;
    private const int SEED = 101;
    private const int TEAMS = 24;
    private const int ROSTER = 46;
    private const int MEDIUM = 10_000;
    private const int MILLION = 1_000_000;
    private const int DIMENSIONS = 512;
    private const int COMPACT = 256;
    private const int QUERIES = 100;
    private const float CENTER = 0.5f;
    private const double P95 = 0.95;
    private static readonly (int Degree, int Width)[] _settings = [(4, 16), (12, 64), (24, 128)];
    private static readonly int[] _widths = [8, 32, 128, 512];
}
