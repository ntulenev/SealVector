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
        float[][] queries, CancellationToken token)
    {
        var decisions = new TeamId?[queries.Length];
        long input = 0, output = 0;
        var timer = Stopwatch.StartNew();
        for (var i = 0; i < cases.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            var source = cases[i].Source;
            var ranked = FlatIndex.Search(teams, queries[i], teams.Count);
            var decision = await DecideAsync(reviewer, source, ranked, token);
            decisions[i] = decision.Team;
            if (decision.Requested)
            {
                input += decision.InputTokens;
                output += decision.OutputTokens;
                Console.WriteLine($"Review {source.Text} -> {decision.Team?.Value ?? "defer"}");
            }
        }
        Console.WriteLine($"Review tokens {input} in, {output} out. Wall time {timer.Elapsed.TotalSeconds:F2} s");
        Evaluation.Decisions("Rules with review", cases, decisions);
    }

    internal static TeamId? AcceptedId(IReadOnlyList<Hit> candidates, ReviewAnswer response) =>
        candidates.SingleOrDefault(h => h.Id == response.Id) is { } hit ? new TeamId(hit.Id) : null;
}
