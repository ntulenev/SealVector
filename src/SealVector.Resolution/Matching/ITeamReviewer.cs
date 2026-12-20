using SealVector.Models.Search;
using SealVector.Resolution.Contracts.Matching;

namespace SealVector.Resolution.Matching;

/// <summary>
/// Offers an optional second opinion on a prefiltered shortlist.
/// </summary>
internal interface ITeamReviewer
{
    /// <summary>
    /// Returns a proposed ID or abstention, with provider usage.
    /// </summary>
    /// <param name="source">
    /// Provider label without its expected answer.
    /// </param>
    /// <param name="candidates">
    /// Allowed shortlist.
    /// </param>
    /// <param name="token">
    /// Cancels the review.
    /// </param>
    Task<ReviewAnswer> ReviewAsync(TeamLabel source,
        IReadOnlyList<Hit> candidates, CancellationToken token);
}
