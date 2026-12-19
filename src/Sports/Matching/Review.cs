using System.Collections.Immutable;
using System.Diagnostics;

using SealVector;

namespace Sports;

/// <summary>Evaluates a constrained second opinion over compatible shortlist entries only.</summary>
internal static class Review
{
    internal static async Task<ReviewDecision> DecideAsync(ITeamReviewer reviewer, TeamLabel source,
        IReadOnlyList<Hit> ranked, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(reviewer);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(ranked);
        token.ThrowIfCancellationRequested();
        if (!source.Text.Any(char.IsLetterOrDigit))
        {
            return new ReviewDecision(null, false, 0, 0);
        }
        var confirmed = IdentityRules.Confirm(source, ranked);
        if (confirmed is not null)
        {
            return new ReviewDecision(confirmed, false, 0, 0);
        }
        var shortlist = ranked.Take(Evaluation.K).Where(h => IdentityRules.Compatible(source, h)).ToImmutableArray();
        if (shortlist.IsEmpty)
        {
            return new ReviewDecision(null, false, 0, 0);
        }
        var response = await reviewer.ReviewAsync(source, shortlist, token);
        token.ThrowIfCancellationRequested();
        return new ReviewDecision(AcceptedId(shortlist, response), true, response.InputTokens, response.OutputTokens);
    }

    internal static async Task RunAsync(ITeamReviewer reviewer, IReadOnlyList<Example> cases,
        IReadOnlyList<VectorRecord> teams,
        float[][] queries, TextWriter report, CancellationToken token, bool hybrid = false)
    {
        var decisions = new TeamId?[queries.Length];
        long input = 0, output = 0;
        var timer = Stopwatch.StartNew();
        for (var i = 0; i < cases.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            var source = cases[i].Source;
            var ranked = FlatIndex.Search(teams, queries[i], teams.Count);
            if (hybrid)
            {
                var compatible = ranked.Where(hit => IdentityRules.Compatible(source, hit));
                ranked = HybridRanking.Rank(source.Text, compatible, DistanceMetric.Cosine, teams.Count, token);
            }
            var decision = await DecideAsync(reviewer, source, ranked, token);
            decisions[i] = decision.Team;
            if (decision.Requested)
            {
                input += decision.InputTokens;
                output += decision.OutputTokens;
                report.WriteLine($"Review {source.Text} -> {decision.Team?.Value ?? "defer"}");
            }
        }
        report.WriteLine($"Review tokens {input} in, {output} out. Wall time {timer.Elapsed.TotalSeconds:F2} s");
        Evaluation.Decisions("Rules with review", cases, decisions, report);
    }

    internal static TeamId? AcceptedId(IReadOnlyList<Hit> candidates, ReviewAnswer response) =>
        candidates.SingleOrDefault(h => h.Id == response.Id) is { } hit ? new TeamId(hit.Id) : null;
}
