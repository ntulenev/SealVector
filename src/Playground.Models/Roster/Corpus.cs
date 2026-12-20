using System.Collections.Immutable;

using Playground.Models.Matching;

using SealVector.Resolution.Contracts.Competitions;
using SealVector.Resolution.Contracts.Roster;

namespace Playground.Models.Roster;

/// <summary>
/// A frozen dataset with checked squad assignments and evaluation keys.
/// </summary>
internal sealed class Corpus
{
    /// <summary>
    /// Snapshots the fixtures and validates unique identities and references between them.
    /// </summary>
    /// <param name="teams">
    /// Teams referenced by roster entries and queries.
    /// </param>
    /// <param name="championships">
    /// Competitions with distinct championship keys.
    /// </param>
    /// <param name="players">
    /// Roster entries linked to known team keys.
    /// </param>
    /// <param name="queries">
    /// Feed examples with optional expected team keys.
    /// </param>
    internal Corpus(IEnumerable<Team> teams, IEnumerable<Championship> championships, IEnumerable<Player> players,
        IEnumerable<Example> queries)
    {
        ArgumentNullException.ThrowIfNull(teams);
        ArgumentNullException.ThrowIfNull(championships);
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(queries);
        Teams = [.. teams];
        Championships = [.. championships];
        Players = [.. players];
        Queries = [.. queries];
        if (Queries.IsEmpty)
        {
            throw new InvalidDataException("A sports experiment requires at least one query.");
        }
        var keys = Teams.Select(team => team.Id).ToHashSet();
        if (Teams.IsEmpty || keys.Count != Teams.Length || Teams.Any(team => !team.Squad.Complete)
            || Players.Select(player => player.Id).Distinct().Count() != Players.Length
            || Championships.Select(cup => cup.Id).Distinct().Count() != Championships.Length)
        {
            throw new InvalidDataException("Expected unique IDs and complete canonical squads.");
        }
        if (Players.Any(player => !keys.Contains(player.Team))
            || Queries.Any(query => query.Expected is { } id && !keys.Contains(id)))
        {
            throw new InvalidDataException("A player or evaluation case references an unknown team.");
        }
    }

    /// <summary>
    /// Gets the teams eligible for matching.
    /// </summary>
    internal ImmutableArray<Team> Teams { get; }

    /// <summary>
    /// Gets the competitions used in championship identity checks.
    /// </summary>
    internal ImmutableArray<Championship> Championships { get; }

    /// <summary>
    /// Gets the players and their team assignments.
    /// </summary>
    internal ImmutableArray<Player> Players { get; }

    /// <summary>
    /// Gets the labeled feed examples used to evaluate resolution.
    /// </summary>
    internal ImmutableArray<Example> Queries { get; }

    /// <summary>
    /// Collects distinct labels in stable corpus order for an embedding batch.
    /// </summary>
    internal string[] Labels() => Teams.Select(team => team.Text)
        .Concat(Championships.Select(cup => cup.Text)).Concat(Players.Select(player => player.Text))
        .Concat(Queries.Select(query => query.Text)).Distinct(StringComparer.Ordinal).ToArray();

    /// <summary>
    /// Builds labels enriched with squad attributes for teams followed by queries.
    /// </summary>
    internal string[] ContextLabels() =>
        Teams.Select(t => Describe(t.Text, t.Squad.Attributes()))
            .Concat(Queries.Select(q => Describe(q.Text, q.Source.Squad.Attributes()))).ToArray();

    private static string Describe(string text, IReadOnlyDictionary<string, string> metadata) =>
        string.Join(" | ", metadata.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Value).Prepend(text));
}
