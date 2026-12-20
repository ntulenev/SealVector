namespace SealVector.Models.Search;

/// <summary>
/// Bounds the number of hits returned by ranking.
/// </summary>
public sealed record ResultLimit
{
    /// <summary>
    /// Creates a validated result limit.
    /// </summary>
    /// <param name="value">
    /// Maximum number of results, at least one.
    /// </param>
    public ResultLimit(int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
        Value = value;
    }

    /// <summary>
    /// Maximum number of results, at least one.
    /// </summary>
    public int Value { get; }
}
