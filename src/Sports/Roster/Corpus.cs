using System.Collections.Immutable;

namespace Sports;

/// <summary>
/// A frozen dataset with checked squad assignments and evaluation keys.
/// </summary>
internal sealed class Corpus
{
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

    internal ImmutableArray<Team> Teams { get; }
    internal ImmutableArray<Championship> Championships { get; }
    internal ImmutableArray<Player> Players { get; }
    internal ImmutableArray<Example> Queries { get; }

    internal string[] Labels() => Teams.Select(team => team.Text)
        .Concat(Championships.Select(cup => cup.Text)).Concat(Players.Select(player => player.Text))
        .Concat(Queries.Select(query => query.Text)).Distinct(StringComparer.Ordinal).ToArray();
}
