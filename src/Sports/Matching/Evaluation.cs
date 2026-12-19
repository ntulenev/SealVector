using System.Diagnostics;

using SealVector;

namespace Sports;

/// <summary>Scores ranking independently of automatic identity decisions.</summary>
internal static class Evaluation
{
    internal static void Report(Example[] cases, VectorRecord[] teams, float[][] queries, VectorSpace space)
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
        var decisions = cases.Zip(cosine).Select(pair => IdentityRules.Confirm(pair.First, pair.Second)).ToArray();
        Decisions("Rules", cases, decisions);
        foreach (var metric in new[] { DistanceMetric.Cosine, DistanceMetric.DotProduct })
        {
            var index = new VectorCollection(new CollectionSpec(space, metric));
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

    internal static void Decisions(string name, IReadOnlyList<Example> cases, IReadOnlyList<string?> predicted)
    {
        var accepted = predicted.Count(x => !string.IsNullOrWhiteSpace(x));
        var correct = cases.Zip(predicted).Count(p => p.First.Expected.Length > 0 && p.First.Expected == p.Second);
        var falseLinks = cases.Zip(predicted).Count(p => p.First.Expected.Length == 0 && p.Second is { Length: > 0 });
        Console.WriteLine($"{name}: correct {correct}/{accepted}, deferred {cases.Count - accepted}, " +
            $"false links on absent {falseLinks}");
    }

    internal static void Ranks(string name, Example[] cases, Hit[][] rankings)
    {
        var mapped = cases.Zip(rankings).Where(p => p.First.Expected.Length > 0).ToArray();
        var first = mapped.Count(p => p.Second[0].Id == p.First.Expected);
        var top = mapped.Count(p => p.Second.Take(K).Any(h => h.Id == p.First.Expected));
        var mistakes = mapped.Where(p => p.Second[0].Id != p.First.Expected)
            .Select(p => $"{p.First.Text} (expected {p.First.Expected}) -> {p.Second[0].Text}");
        Console.WriteLine($"{name}: Top-1 {first}/{mapped.Length}, Top-5 {top}/{mapped.Length}");
        Console.WriteLine(string.Join(", ", mistakes));
    }

    private static Hit[][] Rerank(Example[] cases, Hit[][] rankings, bool hybrid) =>
        cases.Zip(rankings).Select(pair => pair.Second.OrderByDescending(h =>
            IdentityRules.Lexical(pair.First.Text, h.Text) + (hybrid ? h.Score : 0))
            .ThenBy(h => h.Id, StringComparer.Ordinal).ToArray()).ToArray();

    internal const int K = 5;
}
