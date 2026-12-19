namespace Sports;

/// <summary>
/// Ordinal team identity within the sports corpus.
/// </summary>
internal sealed record TeamId
{
    internal TeamId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    internal string Value { get; }
}
