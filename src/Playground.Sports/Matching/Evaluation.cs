using System.Diagnostics;

using SealVector;

namespace Sports;

/// <summary>
/// Scores ranking independently of automatic identity decisions.
/// </summary>
internal static class Evaluation
{
    /// <summary>
    /// Prints identity matching results for players and championships in the corpus.
    /// </summary>
    /// <param name="corpus">
    /// Validated teams, competitions, players and example queries.
    /// </param>
    internal static void ShowIdentities(Corpus corpus)
    {
        var players = corpus.Players.Count(p =>
            IdentityRules.ConfirmPlayer(p.Text, p.Team, p.Position, corpus.Players) == p.Id);
        var competitions = corpus.Championships.Count(c =>
            IdentityRules.ConfirmChampionship(c.Text, c.Sport, c.Format, corpus.Championships) == c.Id);
        Console.WriteLine($"Unique roster keys: players {players}/{corpus.Players.Length}, " +
            $"championships {competitions}/{corpus.Championships.Length}");
    }

    /// <summary>
    /// Prints candidate ranks and squad conflicts for each labeled query.
    /// </summary>
    /// <param name="cases">
    /// Feed labels paired with expected matches or abstentions.
    /// </param>
    /// <param name="teams">
    /// Team records in embedding order.
    /// </param>
    /// <param name="queries">
    /// Query vectors aligned with the evaluation cases.
    /// </param>
    /// <param name="hybrid">
    /// Whether to combine text and vector scores.
    /// </param>
    internal static void ShowRankings(IReadOnlyList<Example> cases, IReadOnlyList<VectorRecord> teams,
        float[][] queries, bool hybrid)
    {
        for (var i = 0; i < cases.Count; i++)
        {
            var query = cases[i];
            var hits = FlatIndex.Search(teams, queries[i], hybrid ? teams.Count : K);
            if (hybrid)
            {
                hits = HybridRanking.Rank(query.Text, hits.Where(h => IdentityRules.Compatible(query.Source, h)),
                    DistanceMetric.Cosine, K);
                if (hits.Length == 0)
                {
                    Console.WriteLine($"{query.Text,-25} manual review required");
                    continue;
                }
            }
            var rank = Array.FindIndex(hits, h => h.Id == query.Expected?.Value) + 1;
            Console.WriteLine($"{query.Text,-25} expected={query.Expected?.Value,-7} rank={rank} " +
                $"nearest={hits[0].Text}");
            if (i == 0)
            {
                ShowCandidates(query.Source, hits);
            }
        }
    }

    private static void ShowCandidates(TeamLabel source, Hit[] hits)
    {
        var confirmed = IdentityRules.Confirm(source, hits);
        var attributes = source.Squad.Attributes();
        foreach (var hit in hits)
        {
            var conflicts = attributes.Except(hit.Metadata).Select(pair => pair.Key);
            var reason = hit.Id == confirmed?.Value ? "confirmed alias"
                : string.Join(", ", conflicts.DefaultIfEmpty("review"));
            Console.WriteLine($"  {hit.Score:F5}  {hit.Text,-30}  {reason}");
        }
    }

    /// <summary>
    /// Compares metric rankings, reranking and deterministic decisions for one vector space.
    /// </summary>
    /// <param name="cases">
    /// Feed labels paired with expected matches or abstentions.
    /// </param>
    /// <param name="teams">
    /// Team records in embedding order.
    /// </param>
    /// <param name="queries">
    /// Query vectors aligned with the evaluation cases.
    /// </param>
    /// <param name="space">
    /// Model and vector width used by the experiment.
    /// </param>
    internal static void Report(IReadOnlyList<Example> cases, VectorRecord[] teams, float[][] queries,
        VectorSpace space)
    {
        var cosine = queries.Select(q => FlatIndex.Search(teams, q, teams.Length)).ToArray();
        var dot = queries.Select(q => FlatIndex.Search(teams, q, teams.Length, DistanceMetric.DotProduct)).ToArray();
        var changed = cosine.Zip(dot).Count(p => !p.First.Take(K).Select(x => x.Id)
            .SequenceEqual(p.Second.Take(K).Select(x => x.Id)));
        var delta = cosine.Zip(dot).Max(pair => pair.First.Max(h =>
            Math.Abs(h.Score - pair.Second.Single(d => d.Id == h.Id).Score)));
        Console.WriteLine($"Unit vector check: max difference {delta:G4}, Top-5 changes {changed}");
        Ranks("Embeddings", cases, cosine);
        Ranks("Levenshtein", cases, Rerank(cases, cosine, false));
        Ranks("Hybrid", cases, Rerank(cases, cosine, true));
        var reranked = cases.Zip(cosine).Select(pair =>
            HybridRanking.Rank(pair.First.Text, pair.Second, DistanceMetric.Cosine, K)).ToArray();
        Ranks("Hybrid (normalized)", cases, reranked);
        var decisions = cases.Zip(cosine)
            .Select(pair => IdentityRules.Confirm(pair.First.Source, pair.Second)).ToArray();
        Decisions("Rules", cases, decisions, Console.Out);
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
                _ = index.SearchVector(queries[i % queries.Length], K);
                times[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
            }
            Array.Sort(times);
            Console.WriteLine($"{metric} p95 {times[(int)(TAIL * times.Length)]:F2} us");
        }
    }

    /// <summary>
    /// Writes accepted, deferred and incorrect match counts for a decision strategy.
    /// </summary>
    /// <param name="name">
    /// Name of the strategy shown in the report.
    /// </param>
    /// <param name="cases">
    /// Feed labels paired with expected matches or abstentions.
    /// </param>
    /// <param name="predicted">
    /// Selected team keys or abstentions in case order.
    /// </param>
    /// <param name="report">
    /// Destination for the evaluation results.
    /// </param>
    internal static void Decisions(string name, IReadOnlyList<Example> cases, IReadOnlyList<TeamId?> predicted,
        TextWriter report)
    {
        var accepted = predicted.Count(x => x is not null);
        var correct = cases.Zip(predicted).Count(p => p.First.Expected is not null && p.First.Expected == p.Second);
        var falseLinks = cases.Zip(predicted).Count(p => p.First.Expected is null && p.Second is not null);
        report.WriteLine($"{name}: correct {correct}/{accepted}, deferred {cases.Count - accepted}, " +
            $"false links on absent {falseLinks}");
    }

    /// <summary>
    /// Reports first-place and shortlist accuracy together with missed team labels.
    /// </summary>
    /// <param name="name">
    /// Name of the strategy shown in the report.
    /// </param>
    /// <param name="cases">
    /// Feed labels paired with expected matches or abstentions.
    /// </param>
    /// <param name="rankings">
    /// Ordered search results for each case.
    /// </param>
    internal static void Ranks(string name, IReadOnlyList<Example> cases, Hit[][] rankings)
    {
        var mapped = cases.Zip(rankings).Where(pair => pair.First.Expected is not null)
            .Select(pair => (pair.First.Text, Expected: pair.First.Expected!.Value, Hits: pair.Second)).ToArray();
        var first = mapped.Count(pair => pair.Hits[0].Id == pair.Expected);
        var top = mapped.Count(pair => pair.Hits.Take(K).Any(hit => hit.Id == pair.Expected));
        var mistakes = mapped.Where(pair => pair.Hits[0].Id != pair.Expected)
            .Select(pair => $"{pair.Text} (expected {pair.Expected}) -> {pair.Hits[0].Text}");
        Console.WriteLine($"{name}: Top-1 {first}/{mapped.Length}, Top-5 {top}/{mapped.Length}");
        Console.WriteLine(string.Join(", ", mistakes));
    }

    private static Hit[][] Rerank(IReadOnlyList<Example> cases, Hit[][] rankings, bool hybrid) =>
        cases.Zip(rankings).Select(pair => pair.Second.OrderByDescending(h =>
            HybridRanking.Lexical(pair.First.Text, h.Text) + (hybrid ? h.Score : 0))
            .ThenBy(h => h.Id, StringComparer.Ordinal).ToArray()).ToArray();

    /// <summary>
    /// Sets the evaluation cutoff to the same candidate count used for review.
    /// </summary>
    internal const int K = Review.SHORTLIST;
}
