namespace Sports;

/// <summary>One labelled sports document.</summary>
/// <param name="Id">Stable source identifier.</param>
/// <param name="Text">English display name.</param>
/// <param name="Metadata">Sport-specific fields.</param>
internal sealed record Club(string Id, string Text, IReadOnlyDictionary<string, string> Metadata);
