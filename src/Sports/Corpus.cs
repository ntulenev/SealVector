namespace Sports;

/// <summary>Fixed sports corpus and held-out labels.</summary>
/// <param name="Teams">Candidate clubs.</param>
/// <param name="Championships">Competitions.</param>
/// <param name="Players">Synthetic rosters.</param>
/// <param name="Queries">Provider test labels.</param>
internal sealed record Corpus(Club[] Teams, Club[] Championships, Club[] Players, Example[] Queries);
