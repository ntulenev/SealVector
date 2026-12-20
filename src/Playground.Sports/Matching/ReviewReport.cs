using System.Diagnostics;

using Playground.Abstractions.Experiments;
using Playground.Models.Matching;

using SealVector.Models.Collections;
using SealVector.Models.Search;
using SealVector.Resolution.Contracts.Matching;
using SealVector.Resolution.Contracts.Roster;
using SealVector.Resolution.Matching;

namespace Playground.Sports.Matching;

/// <summary>
/// Reports accepted and deferred team links and the cost of the experiment.
/// </summary>
internal static class ReviewReport
{
    /// <summary>
    /// Evaluates review decisions and reports elapsed time and token consumption.
    /// </summary>
    /// <param name="reviewer">
    /// Reviewer for cases left unresolved by the deterministic rules.
    /// </param>
    /// <param name="cases">
    /// Feed labels paired with expected matches or abstentions.
    /// </param>
    /// <param name="teams">
    /// Team records in embedding order.
    /// </param>
    /// <param name="queries">
    /// Query vectors aligned with the evaluation cases.
    /// </param>
    /// <param name="report">
    /// Destination for the evaluation results.
    /// </param>
    /// <param name="token">
    /// Cancellation token for the operation.
    /// </param>
    /// <param name="hybrid">
    /// Whether to combine text and vector scores.
    /// </param>
    internal static async Task RunAsync(ITeamReviewer reviewer, IReadOnlyList<Example> cases,
        IReadOnlyList<VectorRecord> teams,
        float[][] queries, IExperimentReport report, CancellationToken token, bool hybrid = false)
    {
        var decisions = new TeamId?[queries.Length];
        var usage = new ReviewUsage();
        var timer = Stopwatch.StartNew();
        for (var i = 0; i < cases.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            var source = cases[i].Source;
            var ranked = FlatIndex.Search(teams, queries[i], teams.Count);
            if (hybrid)
            {
                ranked = HybridRanking.Rank(source.Text, ranked, DistanceMetric.Cosine, teams.Count, token);
            }
            var decision = await Review.DecideAsync(reviewer, source, ranked, token);
            decisions[i] = decision.Team;
            if (decision.Requested)
            {
                usage = usage.Add(decision.Usage);
                report.Review(source, decision.Team);
            }
        }
        report.Usage(usage, timer.Elapsed);
        Evaluation.Decisions("Rules with review", cases, decisions, report);
    }
}
