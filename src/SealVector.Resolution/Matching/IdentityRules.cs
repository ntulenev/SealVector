using SealVector;

namespace Sports;

/// <summary>
/// Separates known identities and hard attributes from candidate similarity.
/// </summary>
internal static class IdentityRules
{
    /// <summary>
    /// Normalizes a label for deterministic identity comparisons.
    /// </summary>
    /// <param name="value">
    /// Original team, player or competition name.
    /// </param>
    internal static string Normalize(string value) =>
        new(value.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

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
        var key = Normalize(source.Text);
        if (key.Length == 0)
        {
            return null;
        }
        var alias = _confirmed.GetValueOrDefault(key);
        var matches = candidates.Where(h => Compatible(source, h)
            && (Normalize(h.Text) == key || alias.Id == h.Id && Normalize(h.Text) == alias.Name)).ToArray();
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
    internal static PlayerId? ConfirmPlayer(string name, TeamId team, string position, IEnumerable<Player> players)
    {
        var key = Normalize(name);
        var matches = players.Where(p => p.Team == team && p.Position == position && Normalize(p.Text) == key)
            .Take(AMBIGUOUS).ToArray();
        return key.Length > 0 && !string.IsNullOrWhiteSpace(position) && matches.Length == 1 ? matches[0].Id : null;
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
    internal static ChampionshipId? ConfirmChampionship(string name, string sport, string format,
        IEnumerable<Championship> championships)
    {
        var key = Normalize(name);
        var matches = championships.Where(c => c.Sport == sport && c.Format == format && Normalize(c.Text) == key)
            .Take(AMBIGUOUS).ToArray();
        return key.Length > 0 && !string.IsNullOrWhiteSpace(sport) && !string.IsNullOrWhiteSpace(format)
            && matches.Length == 1 ? matches[0].Id : null;
    }

    private const int AMBIGUOUS = 2;
    private static readonly Dictionary<string, (string Id, string Name)> _confirmed = new(StringComparer.Ordinal)
    {
        ["MANUTD"] = ("mun", "MANCHESTERUNITED"),
        ["MANCHESTERUTDFC"] = ("mun", "MANCHESTERUNITED"),
        ["LEEDSUTD"] = ("lee", "LEEDSUNITED"),
        ["MANCITY"] = ("mci", "MANCHESTERCITY"),
        ["BAYERNMÜNCHEN"] = ("bay", "BAYERNMUNICH"),
        ["BAYERNMUENCHEN"] = ("bay", "BAYERNMUNICH")
    };
}
