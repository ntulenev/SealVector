using SealVector.Models.Search;
using SealVector.Resolution.Competitions;
using SealVector.Resolution.Contracts.Matching;
using SealVector.Resolution.Contracts.Roster;
using SealVector.Resolution.Roster;

namespace SealVector.Resolution.Matching;

/// <summary>
/// Separates known identities and hard attributes from candidate similarity.
/// </summary>
internal static class IdentityRules
{
    /// <summary>
    /// Checks a candidate against the squad attributes supplied by the feed.
    /// </summary>
    /// <param name="source">
    /// Incoming team label and any known squad attributes.
    /// </param>
    /// <param name="target">
    /// Ranked team hit with squad metadata.
    /// </param>
    internal static bool Compatible(TeamLabel source, Hit target) =>
        source.Squad.Complete && source.Squad == Squad.From(target.Metadata);

    /// <summary>
    /// Returns the team key only when the identity rules resolve the label unambiguously.
    /// </summary>
    /// <param name="source">
    /// Incoming team label and any known squad attributes.
    /// </param>
    /// <param name="candidates">
    /// Ranked candidates available for matching.
    /// </param>
    internal static TeamId? Confirm(TeamLabel source, IReadOnlyList<Hit> candidates)
    {
        var key = new NormalizedName(source.Text);
        if (key.IsEmpty)
        {
            return null;
        }
        _confirmed.TryGetValue(key, out var alias);
        var matches = candidates.Where(h => Compatible(source, h)).Where(hit =>
        {
            var name = new NormalizedName(hit.Text);
            return name == key || alias.Id?.Value == hit.Id && name == alias.Name;
        }).Take(AMBIGUOUS).ToArray();
        return matches.Length == 1 ? new TeamId(matches[0].Id) : null;
    }

    /// <summary>
    /// Finds a unique player by normalized name, team and position.
    /// </summary>
    /// <param name="name">
    /// Player name supplied by the feed.
    /// </param>
    /// <param name="team">
    /// Key of the team the player represents.
    /// </param>
    /// <param name="position">
    /// Expected playing position.
    /// </param>
    /// <param name="players">
    /// Roster to search for the player.
    /// </param>
    internal static PlayerId? ConfirmPlayer(string name, TeamId team, PlayerPosition? position,
        IEnumerable<Player> players)
    {
        var key = new NormalizedName(name);
        var matches = players.Where(p => p.Team == team && p.Position == position
            && new NormalizedName(p.Text) == key)
            .Take(AMBIGUOUS).ToArray();
        return !key.IsEmpty && position is not null && matches.Length == 1 ? matches[0].Id : null;
    }

    /// <summary>
    /// Finds a unique championship by normalized name, sport and competition format.
    /// </summary>
    /// <param name="name">
    /// Championship name supplied by the feed.
    /// </param>
    /// <param name="sport">
    /// Sport in which the competition takes place.
    /// </param>
    /// <param name="format">
    /// Required competition format.
    /// </param>
    /// <param name="championships">
    /// Competitions to search for a unique match.
    /// </param>
    internal static ChampionshipId? ConfirmChampionship(string name, SportName? sport, CompetitionFormat? format,
        IEnumerable<Championship> championships)
    {
        var key = new NormalizedName(name);
        var matches = championships.Where(c => c.Sport == sport && c.Format == format
            && new NormalizedName(c.Text) == key)
            .Take(AMBIGUOUS).ToArray();
        return !key.IsEmpty && sport is not null && format is not null
            && matches.Length == 1 ? matches[0].Id : null;
    }

    private const int AMBIGUOUS = 2;
    private static readonly Dictionary<NormalizedName, (TeamId Id, NormalizedName Name)> _confirmed = new()
    {
        [new("MANUTD")] = (new("mun"), new("MANCHESTERUNITED")),
        [new("MANCHESTERUTDFC")] = (new("mun"), new("MANCHESTERUNITED")),
        [new("LEEDSUTD")] = (new("lee"), new("LEEDSUNITED")),
        [new("MANCITY")] = (new("mci"), new("MANCHESTERCITY")),
        [new("BAYERNMÜNCHEN")] = (new("bay"), new("BAYERNMUNICH")),
        [new("BAYERNMUENCHEN")] = (new("bay"), new("BAYERNMUNICH"))
    };
}
