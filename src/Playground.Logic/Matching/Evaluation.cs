using System.Diagnostics;

using Playground.Abstractions.Experiments;
using Playground.Models.Matching;
using Playground.Models.Roster;

using SealVector.Models.Collections;
using SealVector.Models.Embeddings;
using SealVector.Models.Search;
using SealVector.Resolution.Contracts.Matching;

namespace Playground.Logic.Matching;

/// <summary>
/// Scores ranking independently of automatic identity decisions.
/// </summary>
internal sealed class Evaluation : IExperimentEvaluation
{
    /// <summary>
    /// Uses the report destination selected by the host.
    /// </summary>
    /// <param name="report">
    /// Receives the measurements for this experiment.
    /// </param>
    public Evaluation(IExperimentReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        _report = report;
    }

    /// <inheritdoc/>
    public void ShowIdentities(Corpus corpus)
    {
        ArgumentNullException.ThrowIfNull(corpus);
        var players = corpus.Players.Count(p =>
            IdentityRules.ConfirmPlayer(p.Text, p.Team, p.Position, corpus.Players) == p.Id);
        var competitions = corpus.Championships.Count(c =>
            IdentityRules.ConfirmChampionship(c.Text, c.Sport, c.Format, corpus.Championships) == c.Id);
        _report.Roster(players, corpus.Players.Length, competitions, corpus.Championships.Length);
    }

    /// <inheritdoc/>
    public void ShowRankings(ExperimentSample sample, bool hybrid)
    {
        ArgumentNullException.ThrowIfNull(sample);
        var cases = sample.Cases;
        var teams = sample.Teams;
        var queries = sample.Queries;
        for (var i = 0; i < cases.Length; i++)
        {
            var query = cases[i];
            var hits = FlatIndex.Search(teams, queries[i].AsSpan(), hybrid ? teams.Length : K);
            if (hybrid)
            {
                hits = HybridRanking.Rank(query.Text, hits.Where(h => IdentityRules.Compatible(query.Source, h)),
                    DistanceMetric.Cosine, K);
                if (hits.Length == 0)
                {
                    _report.Deferred(query.Source);
                    continue;
                }
            }
            var rank = Array.FindIndex(hits, h => h.Id == query.Expected?.Value) + 1;
            _report.Rank(query, rank, hits[0]);
            if (i == 0)
            {
                ShowCandidates(query.Source, hits, _report);
            }
        }
    }

    private static void ShowCandidates(TeamLabel source, Hit[] hits, IExperimentReport report)
    {
        var confirmed = IdentityRules.Confirm(source, hits);
        var attributes = source.Squad.Attributes();
        foreach (var hit in hits)
        {
            var conflicts = attributes.Except(hit.Metadata).Select(pair => pair.Key);
            report.Candidate(hit, hit.Id == confirmed?.Value, conflicts);
        }
    }

    /// <inheritdoc/>
    public void Report(ExperimentSample sample, VectorSpace space)
    {
        ArgumentNullException.ThrowIfNull(space);
        ArgumentNullException.ThrowIfNull(sample);
        var cases = sample.Cases;
        var teams = sample.Teams;
        var queries = sample.Queries;
        var cosine = queries.Select(q => FlatIndex.Search(teams, q.AsSpan(), teams.Length)).ToArray();
        var dot = queries.Select(q => FlatIndex.Search(teams, q.AsSpan(), teams.Length,
            DistanceMetric.DotProduct)).ToArray();
        var changed = cosine.Zip(dot).Count(p => !p.First.Take(K).Select(x => x.Id)
            .SequenceEqual(p.Second.Take(K).Select(x => x.Id)));
        var delta = cosine.Zip(dot).Max(pair => pair.First.Max(h =>
            Math.Abs(h.Score - pair.Second.Single(d => d.Id == h.Id).Score)));
        _report.Difference(delta, changed);
        _report.Ranks("Embeddings", new RankingTotals(cases, cosine));
        _report.Ranks("Levenshtein", new RankingTotals(cases, Rerank(cases, cosine, false)));
        _report.Ranks("Hybrid", new RankingTotals(cases, Rerank(cases, cosine, true)));
        var reranked = cases.Zip(cosine).Select(pair =>
            HybridRanking.Rank(pair.First.Text, pair.Second, DistanceMetric.Cosine, K)).ToArray();
        _report.Ranks("Hybrid (normalized)", new RankingTotals(cases, reranked));
        var decisions = cases.Zip(cosine)
            .Select(pair => IdentityRules.Confirm(pair.First.Source, pair.Second)).ToArray();
        _report.Decisions("Rules", new DecisionTotals(cases, decisions));
        foreach (var metric in new[] { DistanceMetric.Cosine, DistanceMetric.DotProduct })
        {
            var index = new VectorIndex(new CollectionSpec(space, metric));
            index.UpsertBatch(teams);
            const int PASSES = 100;
            const double TAIL = 0.95;
            var times = new double[PASSES * queries.Length];
            for (var i = 0; i < times.Length; i++)
            {
                var start = Stopwatch.GetTimestamp();
                _ = index.SearchVector(queries[i % queries.Length].AsSpan(), K);
                times[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
            }
            Array.Sort(times);
            _report.Latency(metric, times[(int)(TAIL * times.Length)]);
        }
    }

    private static Hit[][] Rerank(IReadOnlyList<Example> cases, Hit[][] rankings, bool hybrid) =>
        cases.Zip(rankings).Select(pair => pair.Second.OrderByDescending(h =>
            HybridRanking.Lexical(pair.First.Text, h.Text) + (hybrid ? h.Score : 0))
            .ThenBy(h => h.Id, StringComparer.Ordinal).ToArray()).ToArray();

    /// <summary>
    /// Sets the evaluation cutoff to the same candidate count used for review.
    /// </summary>
    private const int K = ReviewDecision.SHORTLIST;
    private readonly IExperimentReport _report;
}
