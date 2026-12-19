namespace Sports;

/// <summary>Labeled query with independent incoming attributes.</summary>
/// <param name="Text">Provider name.</param>
/// <param name="Expected">Gold ID or empty if absent.</param>
/// <param name="Metadata">Incoming attributes.</param>
internal sealed record Example(
    string Text,
    string Expected,
    IReadOnlyDictionary<string, string> Metadata);
