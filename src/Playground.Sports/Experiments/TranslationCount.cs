namespace Playground.Sports.Experiments;

/// <summary>
/// Number of translated labels appended to a replay batch.
/// </summary>
internal readonly record struct TranslationCount
{
    /// <summary>
    /// Creates a validated translation count.
    /// </summary>
    /// <param name="value">
    /// Additional vector count, zero for the base replay.
    /// </param>
    internal TranslationCount(int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        Value = value;
    }

    /// <summary>
    /// Additional vector count, zero for the base replay.
    /// </summary>
    internal int Value { get; }

    /// <summary>
    /// Identifies the base replay without extra labels.
    /// </summary>
    internal bool IsBase => Value == 0;

    /// <summary>
    /// Computes the expected vector count without wrapping on overflow.
    /// </summary>
    /// <param name="labels">
    /// Original labels in the replay.
    /// </param>
    internal int TotalFor(IReadOnlyList<string> labels) => checked(labels.Count + Value);
}
