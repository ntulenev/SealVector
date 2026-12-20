using System.Collections.Immutable;

using SealVector.Models.Search;
using SealVector.Resolution.Contracts.Matching;
using SealVector.Resolution.Contracts.Roster;

namespace SealVector.Resolution.Matching;

/// <summary>
/// Evaluates a constrained second opinion over compatible shortlist entries only.
/// </summary>
internal static class Review
{
    /// <summary>
    /// Applies deterministic matching before requesting a review of compatible candidates.
    /// </summary>
    /// <param name="reviewer">
    /// Reviewer for cases left unresolved by the deterministic rules.
    /// </param>
    /// <param name="source">
    /// Incoming team label and any known squad attributes.
    /// </param>
    /// <param name="ranked">
    /// Search results ordered from strongest to weakest match.
    /// </param>
    /// <param name="token">
    /// Cancellation token for the operation.
    /// </param>
    internal static async Task<ReviewDecision> DecideAsync(ITeamReviewer reviewer, TeamLabel source,
        IReadOnlyList<Hit> ranked, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(reviewer);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(ranked);
        token.ThrowIfCancellationRequested();
        if (!source.Text.Any(char.IsLetterOrDigit))
        {
            return new ReviewDecision(null, false, default);
        }
        var confirmed = IdentityRules.Confirm(source, ranked);
        if (confirmed is not null)
        {
            return new ReviewDecision(confirmed, false, default);
        }
        var shortlist = ranked.Where(h => IdentityRules.Compatible(source, h)).Take(SHORTLIST).ToImmutableArray();
        if (shortlist.IsEmpty)
        {
            return new ReviewDecision(null, false, default);
        }
        var response = await reviewer.ReviewAsync(source, shortlist, token);
        token.ThrowIfCancellationRequested();
        return new ReviewDecision(AcceptedId(shortlist, response), true, response.Usage);
    }

    /// <summary>
    /// Accepts a reviewer selection only when it belongs to the supplied shortlist.
    /// </summary>
    /// <param name="candidates">
    /// Ranked candidates available for matching.
    /// </param>
    /// <param name="response">
    /// Proposed decision returned by the reviewer.
    /// </param>
    internal static TeamId? AcceptedId(IReadOnlyList<Hit> candidates, ReviewAnswer response) =>
        candidates.SingleOrDefault(h => h.Id == response.Id) is { } hit ? new TeamId(hit.Id) : null;

    /// <summary>
    /// Limits the number of ranked candidates presented for review.
    /// </summary>
    internal const int SHORTLIST = 5;
}
