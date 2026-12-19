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

    internal static double Lexical(string a, string b)
    {
        a = Normalize(a);
        b = Normalize(b);
        if (a.Length == 0 || b.Length == 0)
        {
            return 0;
        }
        var costs = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var diagonal = costs[0];
            costs[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var old = costs[j];
                var substitution = diagonal + (a[i - 1] == b[j - 1] ? 0 : 1);
                costs[j] = Math.Min(substitution, 1 + Math.Min(old, costs[j - 1]));
                diagonal = old;
            }
        }
        return 1 - costs[^1] / (double)Math.Max(a.Length, b.Length);
    }

    private static readonly Dictionary<string, TeamId> _confirmed = new(StringComparer.Ordinal)
    {
        ["MANUTD"] = new("mun"),
        ["MANCHESTERUTDFC"] = new("mun"),
        ["LEEDSUTD"] = new("lee"),
        ["MANCITY"] = new("mci")
    };
}
