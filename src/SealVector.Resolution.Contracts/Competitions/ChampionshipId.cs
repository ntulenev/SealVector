namespace SealVector.Resolution.Contracts.Competitions;

/// <summary>
/// Ordinal championship identity within the sports corpus.
/// </summary>
internal sealed record ChampionshipId
{
    /// <summary>
    /// Validates the key of a championship independently of team and player keys.
    /// </summary>
    /// <param name="value">
    /// Nonblank championship identifier from the fixture.
    /// </param>
    internal ChampionshipId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    /// <summary>
    /// Gets the championship key stored in the corpus.
    /// </summary>
    internal string Value { get; }
}
