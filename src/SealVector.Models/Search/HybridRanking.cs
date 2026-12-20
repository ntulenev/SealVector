namespace SealVector.Models.Search;

/// <summary>
/// Combines bounded edit similarity and a metric-aware vector score.
/// </summary>
public static class HybridRanking
{
    /// <summary>
    /// Reranks a filtered vector shortlist with deterministic ordinal ties.
    /// </summary>
    /// <param name="text">
    /// Query label.
    /// </param>
    /// <param name="hits">
    /// Candidates from the index.
    /// </param>
    /// <param name="metric">
    /// Direction and scale of each raw score.
    /// </param>
    /// <param name="topK">
    /// Maximum results to return.
    /// </param>
    /// <param name="token">
    /// Cancels work between candidates.
    /// </param>
    public static Hit[] Rank(string text, IEnumerable<Hit> hits, DistanceMetric metric, int topK,
        CancellationToken token = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentNullException.ThrowIfNull(hits);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(topK);
        return hits.Select(hit =>
        {
            token.ThrowIfCancellationRequested();
            var vector = NormalizeScore(hit.Score, metric);
            var lexical = Lexical(text, hit.Text);
            var combined = (vector + lexical) / SIGNAL_COUNT;
            return hit with { Hybrid = new HybridEvidence(vector, lexical, combined) };
        }).OrderByDescending(hit => hit.Hybrid!.Combined)
            .ThenBy(hit => hit.Id, StringComparer.Ordinal).Take(topK).ToArray();
    }

    /// <summary>
    /// Measures normalized Levenshtein similarity for short labels.
    /// </summary>
    /// <param name="a">
    /// First label.
    /// </param>
    /// <param name="b">
    /// Second label.
    /// </param>
    public static double Lexical(string a, string b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        if (a.Length > MAX_LENGTH || b.Length > MAX_LENGTH)
        {
            return 0;
        }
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

    private static string Normalize(string value) =>
        new(value.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    private static double NormalizeScore(double score, DistanceMetric metric) => metric switch
    {
        DistanceMetric.Cosine => Math.Clamp((score + 1) / COSINE_RANGE, 0, 1),
        DistanceMetric.DotProduct => MIDPOINT + Math.Atan(score) / Math.PI,
        DistanceMetric.Euclidean => 1 / (1 + score),
        _ => throw new ArgumentOutOfRangeException(nameof(metric))
    };

    private const int MAX_LENGTH = 256;
    private const int SIGNAL_COUNT = 2;
    private const double COSINE_RANGE = 2;
    private const double MIDPOINT = 0.5;
}
