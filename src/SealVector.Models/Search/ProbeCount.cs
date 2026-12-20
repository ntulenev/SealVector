namespace SealVector.Models.Search;

/// <summary>
/// Controls how many IVF partitions can contribute candidates.
/// </summary>
public sealed record ProbeCount
{
    /// <summary>
    /// Creates a validated probe count.
    /// </summary>
    /// <param name="value">
    /// Positive number of lists to probe.
    /// </param>
    public ProbeCount(int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
        Value = value;
    }

    /// <summary>
    /// Positive number of lists to probe.
    /// </summary>
    public int Value { get; }
}
