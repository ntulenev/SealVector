namespace SealVector.Resolution.Contracts.Competitions;

/// <summary>
/// Structure of a competition such as a league or cup.
/// </summary>
internal sealed record CompetitionFormat
{
    /// <summary>
    /// Creates a validated competition format.
    /// </summary>
    /// <param name="value">
    /// Nonblank label preserved exactly for ordinal matching.
    /// </param>
    internal CompetitionFormat(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    /// <summary>
    /// Nonblank label preserved exactly for ordinal matching.
    /// </summary>
    internal string Value { get; }
}
