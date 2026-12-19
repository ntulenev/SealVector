namespace Sports;

/// <summary>
/// Ordinal championship identity within the sports corpus.
/// </summary>
internal sealed record ChampionshipId
{
    internal ChampionshipId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    internal string Value { get; }
}
