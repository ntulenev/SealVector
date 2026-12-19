namespace Sports;

/// <summary>
/// Ordinal player identity within the sports corpus.
/// </summary>
internal sealed record PlayerId
{
    internal PlayerId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    internal string Value { get; }
}
