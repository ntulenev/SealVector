using SealVector;

namespace Sports;

/// <summary>
/// Separates known identities and hard attributes from candidate similarity.
/// </summary>
internal static class IdentityRules
{
    internal static string Normalize(string value) =>
        new(value.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    internal static bool Compatible(TeamLabel source, Hit target) =>
        source.Squad.Complete && source.Squad == Squad.From(target.Metadata);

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

    internal static PlayerId? ConfirmPlayer(string name, TeamId team, string position, IEnumerable<Player> players)
    {
        var key = Normalize(name);
        var matches = players.Where(p => p.Team == team && p.Position == position && Normalize(p.Text) == key)
            .Take(AMBIGUOUS).ToArray();
        return key.Length > 0 && !string.IsNullOrWhiteSpace(position) && matches.Length == 1 ? matches[0].Id : null;
    }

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
