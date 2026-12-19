namespace Sports;

/// <summary>
/// Untrusted proposed link and reported token counts.
/// </summary>
/// <param name="Id">
/// Proposed record identifier, or null on abstention.
/// </param>
/// <param name="InputTokens">
/// Prompt tokens.
/// </param>
/// <param name="OutputTokens">
/// Completion tokens.
/// </param>
internal sealed record ReviewAnswer(string? Id, long InputTokens, long OutputTokens);
