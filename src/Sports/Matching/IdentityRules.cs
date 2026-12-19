using SealVector;

namespace Sports;

/// <summary>Separates known identities and hard attributes from candidate similarity.</summary>
internal static class IdentityRules
{
    internal static string Normalize(string value) =>
        new(value.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    internal static bool Compatible(Example source, Hit target) =>
        _required.All(key => source.Metadata.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value)
            && target.Metadata.TryGetValue(key, out var candidate) && candidate == value);

    internal static string? Confirm(Example source, IReadOnlyList<Hit> candidates)
    {
        var key = Normalize(source.Text);
        var matches = candidates.Where(h => Compatible(source, h)
            && (Normalize(h.Text) == key || _confirmed.GetValueOrDefault(key) == h.Id)).ToArray();
        return matches.Length == 1 ? matches[0].Id : null;
    }

    internal static double Lexical(string a, string b)
    {
        a = Normalize(a);
        b = Normalize(b);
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
        return 1 - costs[^1] / (double)Math.Max(1, Math.Max(a.Length, b.Length));
    }

    private static readonly string[] _required = ["sport", "country", "age", "gender"];
    private static readonly Dictionary<string, string> _confirmed = new(StringComparer.Ordinal)
    {
        ["MANUTD"] = "mun",
        ["MANCHESTERUTDFC"] = "mun",
        ["LEEDSUTD"] = "lee",
        ["MANCITY"] = "mci"
    };
}
