namespace Playground.Routing.Transport;

/// <summary>
/// Outcome of a team identity check with optional review.
/// </summary>
/// <param name="Confirmed">
/// Unique match from deterministic rules.
/// </param>
/// <param name="Candidates">
/// Ranked teams with their eligibility evidence.
/// </param>
/// <param name="Tokens">
/// Embedding input tokens.
/// </param>
/// <param name="CanReview">
/// Whether the host supports chat review.
/// </param>
/// <param name="Suggested">
/// Proposed team from the eligible shortlist.
/// </param>
/// <param name="Reviewed">
/// Whether the chat provider was called.
/// </param>
/// <param name="InputTokens">
/// Chat prompt tokens.
/// </param>
/// <param name="OutputTokens">
/// Chat completion tokens.
/// </param>
internal sealed record ResolutionResponse(
    string? Confirmed,
    IReadOnlyList<CandidateResponse> Candidates,
    int Tokens,
    bool CanReview,
    string? Suggested,
    bool Reviewed,
    long InputTokens,
    long OutputTokens);
