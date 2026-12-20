namespace SealVector.Resolution.Contracts.Matching;

/// <summary>
/// Resolves provider team labels against the local canonical team catalog.
/// </summary>
internal interface ITeamResolution
{
    /// <summary>
    /// Gets whether the host permits an explicit chat review.
    /// </summary>
    bool CanReview { get; }

    /// <summary>
    /// Ranks candidates, checks hard attributes and optionally requests a second opinion.
    /// </summary>
    /// <param name="source">
    /// Incoming team and known attributes.
    /// </param>
    /// <param name="review">
    /// Explicit request to review an unresolved label.
    /// </param>
    /// <param name="token">
    /// Cancels search and review.
    /// </param>
    Task<TeamResolution> ResolveAsync(TeamLabel source, bool review, CancellationToken token);
}
