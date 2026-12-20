using System.Collections.Immutable;

using SealVector.Models.Search;
using SealVector.Resolution.Contracts.Matching;

namespace Playground.Models.Matching;

/// <summary>
/// Shortlist accuracy for known teams and the nearest result for each first-place miss.
/// </summary>
internal sealed class RankingTotals
{
    /// <summary>
    /// Scores one ranking per case and omits absent teams from the denominator.
    /// </summary>
    /// <param name="cases">
    /// Cases in query order.
    /// </param>
    /// <param name="rankings">
    /// Candidate lists in the same order.
    /// </param>
    internal RankingTotals(IReadOnlyList<Example> cases, Hit[][] rankings)
    {
        ArgumentNullException.ThrowIfNull(cases);
        ArgumentNullException.ThrowIfNull(rankings);
        if (cases.Count != rankings.Length)
        {
            throw new ArgumentException("Expected one ranking per example.", nameof(rankings));
        }
        var mapped = cases.Zip(rankings).Where(pair => pair.First.Expected is not null)
            .Select(pair => (Case: pair.First, Expected: pair.First.Expected!.Value, Hits: pair.Second)).ToArray();
        if (mapped.Any(pair => pair.Hits.Length == 0))
        {
            throw new ArgumentException("Expected a nearest result for each known team.", nameof(rankings));
        }
        Total = mapped.Length;
        First = mapped.Count(pair => pair.Hits[0].Id == pair.Expected);
        Top = mapped.Count(pair => pair.Hits.Take(ReviewDecision.SHORTLIST).Any(hit => hit.Id == pair.Expected));
        Mistakes = [.. mapped.Where(pair => pair.Hits[0].Id != pair.Expected)
            .Select(pair => (pair.Case, pair.Hits[0]))];
    }

    /// <summary>
    /// Queries with the correct team ranked first.
    /// </summary>
    internal int First { get; }

    /// <summary>
    /// Queries with the correct team on the shortlist.
    /// </summary>
    internal int Top { get; }

    /// <summary>
    /// Queries with a known target.
    /// </summary>
    internal int Total { get; }

    /// <summary>
    /// Known targets that did not rank first.
    /// </summary>
    internal ImmutableArray<(Example Case, Hit Nearest)> Mistakes { get; }
}
