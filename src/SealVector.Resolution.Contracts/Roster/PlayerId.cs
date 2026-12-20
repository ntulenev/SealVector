namespace SealVector.Resolution.Contracts.Roster;

/// <summary>
/// Ordinal player identity within the sports corpus.
/// </summary>
internal sealed record PlayerId
{
    /// <summary>
    /// Validates the key of an individual player in the roster.
    /// </summary>
    /// <param name="value">
    /// Nonblank player identifier from the fixture.
    /// </param>
    internal PlayerId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    /// <summary>
    /// Gets the player key stored in the corpus.
    /// </summary>
    internal string Value { get; }
}
