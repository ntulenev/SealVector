namespace SealVector.Resolution.Contracts.Roster;

/// <summary>
/// Age division of a squad.
/// </summary>
internal sealed record AgeGroup
{
    /// <summary>
    /// Creates a validated age group.
    /// </summary>
    /// <param name="value">
    /// Nonblank label preserved exactly for ordinal matching.
    /// </param>
    internal AgeGroup(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    /// <summary>
    /// Nonblank label preserved exactly for ordinal matching.
    /// </summary>
    internal string Value { get; }
}
