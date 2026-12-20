namespace Playground.Infrastructure.Fixtures;

/// <summary>
/// The fields read from each row of the bundled sports corpus.
/// </summary>
/// <param name="Id">
/// Key in the seed collection.
/// </param>
/// <param name="Text">
/// Label used to locate a captured vector.
/// </param>
/// <param name="Metadata">
/// Optional sports attributes.
/// </param>
internal sealed record SeedRecord(
    string Id,
    string Text,
    IReadOnlyDictionary<string, string>? Metadata);
