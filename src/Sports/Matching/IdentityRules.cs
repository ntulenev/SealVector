using SealVector;

namespace Sports;

/// <summary>Separates known identities and hard attributes from candidate similarity.</summary>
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
            && (Normalize(h.Text) == key || alias?.Value == h.Id)).ToArray();
        return matches.Length == 1 ? new TeamId(matches[0].Id) : null;
    }

    private static readonly Dictionary<string, TeamId> _confirmed = new(StringComparer.Ordinal)
    {
        ["MANUTD"] = new("mun"),
        ["MANCHESTERUTDFC"] = new("mun"),
        ["LEEDSUTD"] = new("lee"),
        ["MANCITY"] = new("mci")
    };
}
