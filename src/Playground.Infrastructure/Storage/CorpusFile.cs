using Playground.Models.Matching;
using Playground.Models.Roster;

using SealVector.Resolution.Contracts.Competitions;
using SealVector.Resolution.Contracts.Matching;
using SealVector.Resolution.Contracts.Roster;

namespace Playground.Infrastructure.Storage;

/// <summary>
/// Maps the original JSON document to typed identities before matching.
/// </summary>
/// <param name="Teams">
/// Candidate squads.
/// </param>
/// <param name="Championships">
/// Competitions.
/// </param>
/// <param name="Players">
/// Rosters with team display names.
/// </param>
/// <param name="Queries">
/// Labeled test cases.
/// </param>
internal sealed record CorpusFile(CorpusRow[] Teams, CorpusRow[] Championships, CorpusRow[] Players,
    CorpusRow[] Queries) : SportsData(Teams, Championships, Players)
{
    /// <summary>
    /// Converts fixture rows to typed identities and resolves roster references.
    /// </summary>
    internal Corpus Resolve()
    {
        ValidateCollections();
        if (Queries is null || Teams.Concat(Championships).Concat(Players).Any(row => row.Metadata is null)
            || Queries.Any(row => row?.Metadata is null || string.IsNullOrWhiteSpace(row.Text)))
        {
            throw new InvalidDataException("Incomplete sports fixture.");
        }
        var teams = Teams.Select(row => new Team(new TeamId(CorpusRow.Check(row.Id)), row.Text,
            Squad.From(row.Metadata))).ToArray();
        var byName = teams.ToLookup(team => team.Text, StringComparer.Ordinal);
        var players = Players.Select(row =>
        {
            var matches = byName[row.Required(TEAM)].ToArray();
            if (matches.Length != 1)
            {
                throw new InvalidDataException("A player must reference one unambiguous team.");
            }
            return new Player(new PlayerId(CorpusRow.Check(row.Id)), row.Text, matches[0].Id,
                new PlayerPosition(row.Required(POSITION)));
        });
        var cups = Championships.Select(row => new Championship(new ChampionshipId(CorpusRow.Check(row.Id)),
            row.Text, new SportName(row.Required(SPORT)), new CompetitionFormat(row.Required(FORMAT))));
        var cases = Queries.Select(row => new Example(new TeamLabel(row.Text, Squad.From(row.Metadata)),
            row.Expected == string.Empty ? null : new TeamId(CorpusRow.Check(row.Expected))));
        return new Corpus(teams, cups, players, cases);
    }

    private const string TEAM = "team";
    private const string POSITION = "position";
    private const string SPORT = "sport";
    private const string FORMAT = "format";
}
