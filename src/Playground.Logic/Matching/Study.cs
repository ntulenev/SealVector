using Playground.Abstractions.Experiments;
using Playground.Models.Matching;
using Playground.Models.Roster;

using SealVector.Models.Analysis;
using SealVector.Models.Collections;
using SealVector.Models.Embeddings;
using SealVector.Models.Search;
using SealVector.Resolution.Contracts.Matching;

namespace Playground.Logic.Matching;

/// <summary>
/// Replays context, translation, projection and index experiments independently of model training.
/// </summary>
internal sealed class Study : IExperimentStudy
{
    /// <summary>
    /// Uses the report destination selected by the host.
    /// </summary>
    /// <param name="report">
    /// Receives the measurements for this experiment.
    /// </param>
    public Study(IExperimentReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        _report = report;
    }

    /// <inheritdoc/>
    public void Extras(ExperimentSample sample, Corpus corpus, int inputCount, EmbeddingBatch batch)
    {
        ArgumentNullException.ThrowIfNull(sample);
        ArgumentNullException.ThrowIfNull(corpus);
        ArgumentNullException.ThrowIfNull(batch);
        IReadOnlyList<VectorRecord> teams = sample.Teams;
        _report.Context(batch.InputTokens);
        var vectors = batch.Vectors;
        var contextual = teams.Select((t, i) => new VectorRecord(t.Id, t.Text, vectors[i])).ToArray();
        _report.Ranks("With context", new RankingTotals(corpus.Queries, vectors[teams.Count..inputCount]
            .Select(q => FlatIndex.Search(contextual, q, K)).ToArray()));
        var other = teams.Select((t, i) => new VectorRecord(t.Id, t.Text, vectors[i + inputCount])).ToArray();
        var expected = corpus.Teams.Select(t => new Example(new TeamLabel(t.Text, t.Squad), t.Id)).ToArray();
        _report.Ranks("English to translated", new RankingTotals(expected,
            teams.Select(t => FlatIndex.Search(other, t.Vector.AsSpan(), K)).ToArray()));
        _report.Ranks("Translated to English", new RankingTotals(expected,
            other.Select(t => FlatIndex.Search(teams, t.Vector.AsSpan(), K)).ToArray()));
    }

    /// <inheritdoc/>
    public void Measure(ExperimentSample sample, VectorSpace space, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(sample);
        ArgumentNullException.ThrowIfNull(space);
        token.ThrowIfCancellationRequested();
        Indexes(space, sample.Teams, sample.Queries.Select(q => q.ToArray()).ToArray(), _report);
        token.ThrowIfCancellationRequested();
        Synthetic(_report);
    }

    /// <summary>
    /// Benchmarks index strategies on reproducible synthetic player features.
    /// </summary>
    /// <param name="report">
    /// Presentation destination for the computed results.
    /// </param>
    private static void Synthetic(IExperimentReport report)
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
    private static void Indexes(VectorSpace space, IReadOnlyList<VectorRecord> teams, float[][] queries,
        IExperimentReport report)
    {
        report.Measurements(Comparison.Run(new CollectionSpec(space), teams, queries, K));
        var map = Projection.Pca(teams).Select(p => new VectorRecord(p.Id, p.Id, [(float)p.X, (float)p.Y])).ToArray();
        var recall = teams.Zip(map).Average(p =>
        {
            var truth = Nearest(teams, p.First);
            var projected = Nearest(map, p.Second);
            return projected.Intersect(truth).Count() / (double)K;
        });
        report.Projection(recall);
    }

    private static string[] Nearest(IReadOnlyList<VectorRecord> rows, VectorRecord item) =>
        FlatIndex.Search(rows.Where(r => r.Id != item.Id), item.Vector.AsSpan(), K, DistanceMetric.Euclidean)
            .Select(h => h.Id).ToArray();

    private const int K = ReviewDecision.SHORTLIST;
    private readonly IExperimentReport _report;
}
