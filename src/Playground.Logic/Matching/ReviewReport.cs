using System.Diagnostics;

using Playground.Abstractions.Experiments;
using Playground.Models.Matching;

using SealVector.Models.Search;
using SealVector.Resolution.Contracts.Matching;
using SealVector.Resolution.Contracts.Roster;

namespace Playground.Logic.Matching;

/// <summary>
/// Reports accepted and deferred team links and the cost of the experiment.
/// </summary>
internal sealed class ReviewReport : IReviewEvaluation
{
    /// <summary>
    /// Uses the report destination selected by the host.
    /// </summary>
    /// <param name="reviewer">
    /// Policy that limits review to eligible candidates.
    /// </param>
    /// <param name="report">
    /// Receives the measurements for this experiment.
    /// </param>
    public ReviewReport(ITeamReviewPolicy reviewer, IExperimentReport report)
    {
        ArgumentNullException.ThrowIfNull(reviewer);
        ArgumentNullException.ThrowIfNull(report);
        _reviewer = reviewer;
        _report = report;
    }

    /// <inheritdoc/>
    public async Task RunAsync(ExperimentSample sample, bool hybrid, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(sample);
        var cases = sample.Cases;
        var teams = sample.Teams;
        var queries = sample.Queries;
        var decisions = new TeamId?[queries.Length];
        var usage = new ReviewUsage();
        var timer = Stopwatch.StartNew();
        for (var i = 0; i < cases.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            var source = cases[i].Source;
            var ranked = FlatIndex.Search(teams, queries[i].AsSpan(), teams.Length);
            if (hybrid)
            {
                ranked = HybridRanking.Rank(source.Text, ranked, DistanceMetric.Cosine, teams.Length, token);
            }
            var decision = await _reviewer.DecideAsync(source, ranked, token);
            decisions[i] = decision.Team;
            if (decision.Requested)
            {
                usage = usage.Add(decision.Usage);
                _report.Review(source, decision.Team);
            }
        }
        _report.Usage(usage, timer.Elapsed);
        _report.Decisions("Rules with review", new DecisionTotals(cases, decisions));
    }

    private readonly ITeamReviewPolicy _reviewer;
    private readonly IExperimentReport _report;
}
