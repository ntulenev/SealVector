namespace SealVector.Transport.Wire;

/// <summary>
/// Input document for a single write or batch import.
/// </summary>
/// <param name="Id">
/// Document key.
/// </param>
/// <param name="Text">
/// Display label.
/// </param>
/// <param name="Metadata">
/// Attributes.
/// </param>
/// <param name="Vector">
/// Coordinates or null to embed text.
/// </param>
public sealed record Document(
    string Id,
    string Text,
    IReadOnlyDictionary<string, string>? Metadata = null,
    float[]? Vector = null);
