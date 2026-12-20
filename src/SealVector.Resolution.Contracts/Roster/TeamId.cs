namespace SealVector.Resolution.Contracts.Roster;

/// <summary>
/// Ordinal team identity within the sports corpus.
/// </summary>
internal sealed record TeamId
{
    /// <summary>
    /// Validates the roster key that identifies a team across fixtures.
    /// </summary>
    /// <param name="value">
    /// Nonblank team identifier from the fixture.
    /// </param>
    internal TeamId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    /// <summary>
    /// Gets the team key stored in the corpus.
    /// </summary>
    internal string Value { get; }
}
