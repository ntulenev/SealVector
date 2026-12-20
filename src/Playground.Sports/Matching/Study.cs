using Playground.Abstractions.Experiments;
using Playground.Models.Matching;
using Playground.Models.Roster;

using SealVector.Models.Analysis;
using SealVector.Models.Collections;
using SealVector.Models.Embeddings;
using SealVector.Models.Search;
using SealVector.Resolution.Contracts.Matching;

namespace Playground.Sports.Matching;

/// <summary>
/// Replays context, translation, projection and index experiments independently of model training.
/// </summary>
internal static class Study
{
    /// <summary>
    /// Builds labels enriched with squad attributes for teams followed by queries.
    /// </summary>
    /// <param name="corpus">
    /// Validated teams, competitions, players and example queries.
    /// </param>
    internal static string[] ContextLabels(Corpus corpus) =>
        corpus.Teams.Select(t => Describe(t.Text, t.Squad.Attributes()))
            .Concat(corpus.Queries.Select(q => Describe(q.Text, q.Source.Squad.Attributes()))).ToArray();

    /// <summary>
    /// Compares contextual labels and retrieval across embedding spaces.
    /// </summary>
    /// <param name="corpus">
    /// Validated teams, competitions, players and example queries.
    /// </param>
    /// <param name="teams">
    /// Team records in embedding order.
    /// </param>
    /// <param name="inputCount">
    /// Number of labels in the first segment of the batch.
    /// </param>
    /// <param name="batch">
    /// Embedding results for the additional study labels.
    /// </param>
    /// <param name="report">
    /// Presentation destination for the computed results.
    /// </param>
    internal static void Extras(Corpus corpus, IReadOnlyList<VectorRecord> teams, int inputCount,
        EmbeddingBatch batch, IExperimentReport report)
    {
        report.Context(batch.InputTokens);
        var vectors = batch.Vectors;
        var contextual = teams.Select((t, i) => new VectorRecord(t.Id, t.Text, vectors[i])).ToArray();
        Evaluation.Ranks("With context", corpus.Queries, vectors[teams.Count..inputCount]
            .Select(q => FlatIndex.Search(contextual, q, Evaluation.K)).ToArray(), report);
        var other = teams.Select((t, i) => new VectorRecord(t.Id, t.Text, vectors[i + inputCount])).ToArray();
        var expected = corpus.Teams.Select(t => new Example(new TeamLabel(t.Text, t.Squad), t.Id)).ToArray();
        Evaluation.Ranks("English to translated", expected,
            teams.Select(t => FlatIndex.Search(other, t.Vector.AsSpan(), Evaluation.K)).ToArray(), report);
        Evaluation.Ranks("Translated to English", expected,
            other.Select(t => FlatIndex.Search(teams, t.Vector.AsSpan(), Evaluation.K)).ToArray(), report);
    }

    /// <summary>
    /// Benchmarks index strategies on reproducible synthetic player features.
    /// </summary>
    /// <param name="report">
    /// Presentation destination for the computed results.
    /// </param>
    internal static void Synthetic(IExperimentReport report)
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
        report.Synthetic(COUNT, WIDTH, QUERIES, SEED);
        Indexes(new VectorSpace("synthetic", WIDTH), players, queries, report);
    }

    /// <summary>
    /// Reports index performance, partition sizes and neighborhood recall after projection.
    /// </summary>
    /// <param name="space">
    /// Model and vector width used by the experiment.
    /// </param>
    /// <param name="teams">
    /// Team records in embedding order.
    /// </param>
    /// <param name="queries">
    /// Query vectors aligned with the evaluation cases.
    /// </param>
    /// <param name="report">
    /// Presentation destination for the computed results.
    /// </param>
    internal static void Indexes(VectorSpace space, VectorRecord[] teams, float[][] queries,
        IExperimentReport report)
    {
        report.Measurements(Comparison.Run(new CollectionSpec(space), teams, queries, Evaluation.K));
        var map = Projection.Pca(teams).Select(p => new VectorRecord(p.Id, p.Id, [(float)p.X, (float)p.Y])).ToArray();
        var recall = teams.Zip(map).Average(p =>
        {
            var truth = Nearest(teams, p.First);
            var projected = Nearest(map, p.Second);
            return projected.Intersect(truth).Count() / (double)Evaluation.K;
        });
        report.Projection(recall);
    }

    private static string[] Nearest(VectorRecord[] rows, VectorRecord item) =>
        FlatIndex.Search(rows.Where(r => r.Id != item.Id), item.Vector.AsSpan(), Evaluation.K, DistanceMetric.Euclidean)
            .Select(h => h.Id).ToArray();

    private static string Describe(string text, IReadOnlyDictionary<string, string> metadata) =>
        string.Join(" | ", metadata.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Value).Prepend(text));
}
