using System.Collections.Immutable;

using SealVector.Models.Search;
using SealVector.Resolution.Contracts.Matching;
using SealVector.Resolution.Contracts.Roster;

namespace SealVector.Resolution.Matching;

/// <summary>
/// Evaluates a constrained second opinion over compatible shortlist entries only.
/// </summary>
internal sealed class Review : ITeamReviewPolicy
{
    /// <summary>
    /// Applies deterministic matching before requesting a review of compatible candidates.
    /// </summary>
    /// <param name="reviewer">
    /// Reviewer for cases left unresolved by the deterministic rules.
    /// </param>
    public Review(ITeamReviewer reviewer)
    {
        ArgumentNullException.ThrowIfNull(reviewer);
        _reviewer = reviewer;
    }

    /// <inheritdoc/>
    public async Task<ReviewDecision> DecideAsync(TeamLabel source,
        IReadOnlyList<Hit> ranked, CancellationToken token)
    {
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
        var shortlist = ranked.Where(h => IdentityRules.Compatible(source, h))
            .Take(ReviewDecision.SHORTLIST).ToImmutableArray();
        if (shortlist.IsEmpty)
        {
            return new ReviewDecision(null, false, default);
        }
        var response = await _reviewer.ReviewAsync(source, shortlist, token);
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

    private readonly ITeamReviewer _reviewer;
}
