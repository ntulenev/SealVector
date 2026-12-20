namespace SealVector.Resolution.Contracts.Roster;

/// <summary>
/// Gender category of the squad.
/// </summary>
internal sealed record SquadCategory
{
    /// <summary>
    /// Creates a validated squad category.
    /// </summary>
    /// <param name="value">
    /// Nonblank label preserved exactly for ordinal matching.
    /// </param>
    internal SquadCategory(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    /// <summary>
    /// Nonblank label preserved exactly for ordinal matching.
    /// </summary>
    internal string Value { get; }
}
