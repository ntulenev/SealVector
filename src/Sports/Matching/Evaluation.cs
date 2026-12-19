using System.Diagnostics;

using SealVector;

namespace Sports;

/// <summary>Scores ranking independently of automatic identity decisions.</summary>
internal static class Evaluation
{
    internal static void ShowRankings(IReadOnlyList<Example> cases, IReadOnlyList<VectorRecord> teams,
        float[][] queries)
    {
        for (var i = 0; i < cases.Count; i++)
        {
            var query = cases[i];
            var hits = FlatIndex.Search(teams, queries[i], K);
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

    internal static void Decisions(string name, IReadOnlyList<Example> cases, IReadOnlyList<TeamId?> predicted,
        TextWriter report)
    {
        var accepted = predicted.Count(x => x is not null);
        var correct = cases.Zip(predicted).Count(p => p.First.Expected is not null && p.First.Expected == p.Second);
        var falseLinks = cases.Zip(predicted).Count(p => p.First.Expected is null && p.Second is not null);
        report.WriteLine($"{name}: correct {correct}/{accepted}, deferred {cases.Count - accepted}, " +
            $"false links on absent {falseLinks}");
    }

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

    internal const int K = 5;
}
