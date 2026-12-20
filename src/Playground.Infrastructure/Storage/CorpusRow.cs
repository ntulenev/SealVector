namespace Playground.Infrastructure.Storage;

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
    /// <summary>
    /// Returns a mandatory metadata value or rejects the incomplete fixture.
    /// </summary>
    /// <param name="field">
    /// Name of the required metadata attribute.
    /// </param>
    internal string Required(string field) => Check(Metadata.GetValueOrDefault(field));

    /// <summary>
    /// Validates a required fixture string before it enters the domain.
    /// </summary>
    /// <param name="value">
    /// Fixture value that must contain non-whitespace text.
    /// </param>
    internal static string Check(string? value) => string.IsNullOrWhiteSpace(value)
        ? throw new InvalidDataException("Missing required sports fixture value.") : value;
}
