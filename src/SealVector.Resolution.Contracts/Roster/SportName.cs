namespace SealVector.Resolution.Contracts.Roster;

/// <summary>
/// Sport played by a squad or in a competition.
/// </summary>
internal sealed record SportName
{
    /// <summary>
    /// Creates a validated sport name.
    /// </summary>
    /// <param name="value">
    /// Nonblank label preserved exactly for ordinal matching.
    /// </param>
    internal SportName(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    /// <summary>
    /// Nonblank label preserved exactly for ordinal matching.
    /// </summary>
    internal string Value { get; }
}
