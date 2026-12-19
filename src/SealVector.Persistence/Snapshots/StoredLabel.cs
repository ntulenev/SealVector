namespace SealVector;

/// <summary>
/// Metadata for one row at a known vector ordinal.
/// </summary>
/// <param name="Position">
/// Zero-based vector ordinal.
/// </param>
/// <param name="Id">
/// Record key.
/// </param>
/// <param name="Text">
/// Source label.
/// </param>
/// <param name="Metadata">
/// User attributes.
/// </param>
internal sealed record StoredLabel(int Position, string Id, string Text, IReadOnlyDictionary<string, string> Metadata);
