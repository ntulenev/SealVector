namespace SealVector.Models.Search;

/// <summary>
/// Controls the HNSW frontier during a query.
/// </summary>
public sealed record SearchWidth
{
    /// <summary>
    /// Creates a validated search width.
    /// </summary>
    /// <param name="value">
    /// Positive number of candidates to retain.
    /// </param>
    public SearchWidth(int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
        Value = value;
    }

    /// <summary>
    /// Positive number of candidates to retain.
    /// </summary>
    public int Value { get; }

    /// <summary>
    /// Widens the frontier when the requested results would exceed its capacity.
    /// </summary>
    /// <param name="limit">
    /// Number of hits requested by the caller.
    /// </param>
    internal SearchWidth ForResults(ResultLimit limit) => Value >= limit.Value ? this : new(limit.Value);
}
