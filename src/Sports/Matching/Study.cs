using System.IO.Compression;
using System.Text.Json;

using SealVector;

namespace Sports;

/// <summary>Replays context, translation, projection and index experiments independently of model training.</summary>
internal static class Study
{
    internal static async Task ExtrasAsync(IEmbeddingProvider provider, Corpus corpus, VectorSpace space,
        VectorRecord[] teams, bool refresh)
    {
        const string TRANSLATIONS = "translations.json";
        const string EXTRA = "additional.json";
        const string CACHE = ".sealvector";
        var file = Path.Combine(CACHE, EXTRA);
        var inputs = corpus.Teams.Select(t => Describe(t.Text, t.Metadata))
            .Concat(corpus.Queries.Select(q => Describe(q.Text, q.Metadata))).ToArray();
        Replay replay;
        if (refresh)
        {
            var translated = JsonSerializer.Deserialize<string[]>(File.ReadAllText(Path.Combine(CACHE, TRANSLATIONS)))!;
            if (translated.Length != teams.Length)
            {
                throw new InvalidDataException("One translated name per team is required.");
            }
            var batch = await provider.GenerateBatchAsync(space, [.. inputs, .. translated], default);
            replay = new Replay(space, inputs, batch);
            File.WriteAllText(file, JsonSerializer.Serialize(replay));
        }
        else
        {
            const string REPLAY = "replay/additional.json.gz";
            var fallback = Path.Combine(AppContext.BaseDirectory, REPLAY);
            using Stream stream = File.Exists(file) ? File.OpenRead(file)
                : new GZipStream(File.OpenRead(fallback), CompressionMode.Decompress);
            replay = JsonSerializer.Deserialize<Replay>(stream)!;
        }
        if (replay.Space != space || !replay.Labels.SequenceEqual(inputs))
        {
            throw new InvalidDataException("Refresh additional embeddings for this dataset.");
        }
        Console.WriteLine($"Context and translation tokens {replay.Batch.InputTokens}");
        var vectors = replay.Batch.Vectors;
        var contextual = teams.Select((t, i) => new VectorRecord(t.Id, t.Text, vectors[i])).ToArray();
        Evaluation.Ranks("With context", corpus.Queries, vectors[teams.Length..inputs.Length]
            .Select(q => FlatIndex.Search(contextual, q, Evaluation.K)).ToArray());
        var other = teams.Select((t, i) => new VectorRecord(t.Id, t.Text, vectors[i + inputs.Length])).ToArray();
        var expected = corpus.Teams.Select(t => new Example(t.Text, t.Id, t.Metadata)).ToArray();
        Evaluation.Ranks("English to translated", expected,
            teams.Select(t => FlatIndex.Search(other, t.Vector.AsSpan(), Evaluation.K)).ToArray());
        Evaluation.Ranks("Translated to English", expected,
            other.Select(t => FlatIndex.Search(teams, t.Vector.AsSpan(), Evaluation.K)).ToArray());
    }

    internal static void Synthetic()
    {
        const int COUNT = 1000;
        const int WIDTH = 64;
        const int QUERIES = 50;
        const int SEED = 101;
        var random = new Random(SEED);
        float[] Features()
        {
            const float CENTER = 0.5f;
            return Enumerable.Range(0, WIDTH).Select(_ => random.NextSingle() - CENTER).ToArray();
        }
        var players = Enumerable.Range(0, COUNT)
            .Select(i => new VectorRecord($"player-{i}", $"Player {i}", Features())).ToArray();
        var queries = Enumerable.Range(0, QUERIES).Select(_ => Features()).ToArray();
        Console.WriteLine($"Synthetic player features: {COUNT} x {WIDTH}, {QUERIES} queries, seed {SEED}");
        Indexes(new VectorSpace("synthetic", WIDTH), players, queries);
    }

    internal static void Indexes(VectorSpace space, VectorRecord[] teams, float[][] queries)
    {
        Console.WriteLine("Variant | recall | p50 us | p95 us | vector bytes | build allocated | build ms");
        var results = Comparison.Run(new CollectionSpec(space), teams, queries, Evaluation.K);
        foreach (var m in results)
        {
            Console.WriteLine($"{m.Variant} | {m.Recall:F4} | {m.P50Us:F2} | {m.P95Us:F2} | " +
                $"{m.PayloadBytes} | {m.BuildAllocated} | {m.BuildMs:F3}");
        }
        Console.WriteLine($"Partition sizes: {string.Join(", ", results.First(m => m.Lists.Length > 0).Lists)}");
        var map = Projection.Pca(teams).Select(p => new VectorRecord(p.Id, p.Id, [(float)p.X, (float)p.Y])).ToArray();
        var recall = teams.Zip(map).Average(p =>
        {
            var truth = Nearest(teams, p.First);
            var projected = Nearest(map, p.Second);
            return projected.Intersect(truth).Count() / (double)Evaluation.K;
        });
        Console.WriteLine($"2D Euclidean recall against original Euclidean: {recall:F4}");
    }

    private static string[] Nearest(VectorRecord[] rows, VectorRecord item) =>
        FlatIndex.Search(rows.Where(r => r.Id != item.Id), item.Vector.AsSpan(), Evaluation.K, DistanceMetric.Euclidean)
            .Select(h => h.Id).ToArray();

    private static string Describe(string text, IReadOnlyDictionary<string, string> metadata) =>
        string.Join(" | ", metadata.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Value).Prepend(text));
}
