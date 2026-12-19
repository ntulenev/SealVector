namespace Sports;

/// <summary>
/// Records only a verified team key and the usage of an optional review.
/// </summary>
/// <param name="Team">
/// Confirmed or shortlisted team, or null when the match remains unresolved.
/// </param>
/// <param name="Requested">
/// Whether the decision required a reviewer.
/// </param>
/// <param name="InputTokens">
/// Prompt tokens, including requests that abstained.
/// </param>
/// <param name="OutputTokens">
/// Completion tokens, including rejected proposals.
/// </param>
internal sealed record ReviewDecision(TeamId? Team, bool Requested, long InputTokens, long OutputTokens);
