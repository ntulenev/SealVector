namespace SealVector.Resolution.Contracts.Roster;

/// <summary>
/// Playing role within one team.
/// </summary>
internal sealed record PlayerPosition
{
    /// <summary>
    /// Creates a validated player position.
    /// </summary>
    /// <param name="value">
    /// Nonblank label preserved exactly for ordinal matching.
    /// </param>
    internal PlayerPosition(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    /// <summary>
    /// Nonblank label preserved exactly for ordinal matching.
    /// </summary>
    internal string Value { get; }
}
