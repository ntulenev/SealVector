using SealVector.Models.Search;

namespace SealVector.Resolution.Contracts.Matching;

/// <summary>
/// Resolves a ranked team shortlist with an optional second opinion.
/// </summary>
internal interface ITeamReviewPolicy
{
    /// <summary>
    /// Confirms deterministic matches and reviews only compatible unresolved candidates.
    /// </summary>
    /// <param name="source">
    /// Incoming team label and any known squad attributes.
    /// </param>
    /// <param name="ranked">
    /// Search results ordered from strongest to weakest match.
    /// </param>
    /// <param name="token">
    /// Cancellation token for the operation.
    /// </param>
    Task<ReviewDecision> DecideAsync(TeamLabel source, IReadOnlyList<Hit> ranked, CancellationToken token);
}
