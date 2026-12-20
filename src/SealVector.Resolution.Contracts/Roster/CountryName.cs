namespace SealVector.Resolution.Contracts.Roster;

/// <summary>
/// Country of the national association.
/// </summary>
internal sealed record CountryName
{
    /// <summary>
    /// Creates a validated country name.
    /// </summary>
    /// <param name="value">
    /// Nonblank label preserved exactly for ordinal matching.
    /// </param>
    internal CountryName(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    /// <summary>
    /// Nonblank label preserved exactly for ordinal matching.
    /// </summary>
    internal string Value { get; }
}
