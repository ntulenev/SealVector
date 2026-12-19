namespace Sports;

/// <summary>
/// Original sports fixture row before identity resolution.
/// </summary>
/// <param name="Text">
/// Display name.
/// </param>
/// <param name="Metadata">
/// Section-specific attributes.
/// </param>
/// <param name="Id">
/// Document identifier for a canonical row.
/// </param>
/// <param name="Expected">
/// Expected identifier for a query.
/// </param>
internal sealed record CorpusRow(string Text, IReadOnlyDictionary<string, string> Metadata,
    string? Id = null, string? Expected = null)
{
    internal string Required(string field) => Check(Metadata.GetValueOrDefault(field));

    internal static string Check(string? value) => string.IsNullOrWhiteSpace(value)
        ? throw new InvalidDataException("Missing required sports fixture value.") : value;
}
