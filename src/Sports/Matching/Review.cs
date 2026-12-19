using System.Diagnostics;

using SealVector;

namespace Sports;

/// <summary>Tests a constrained second opinion over compatible shortlist entries only.</summary>
internal static class Review
{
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
            decisions[i] = IdentityRules.Confirm(source, ranked);
            var valid = ranked.Take(Evaluation.K).Where(h => IdentityRules.Compatible(source, h)).ToArray();
            if (decisions[i] is not null || valid.Length == 0)
            {
                continue;
            }
            var response = await reviewer.ReviewAsync(source, valid, token);
            input += response.InputTokens;
            output += response.OutputTokens;
            decisions[i] = AcceptedId(valid, response);
            Console.WriteLine($"Review {source.Text} -> {decisions[i]?.Value ?? "defer"}");
        }
        Console.WriteLine($"Review tokens {input} in, {output} out. Wall time {timer.Elapsed.TotalSeconds:F2} s");
        Evaluation.Decisions("Rules with review", cases, decisions);
    }

    internal static TeamId? AcceptedId(IReadOnlyList<Hit> candidates, ReviewAnswer response) =>
        candidates.SingleOrDefault(h => h.Id == response.Id) is { } hit ? new TeamId(hit.Id) : null;
}
