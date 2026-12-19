using SealVector;

namespace Sports;

/// <summary>Offers an optional second opinion on a prefiltered shortlist.</summary>
internal interface ITeamReviewer
{
    /// <summary>Returns a proposed ID or abstention, with provider usage.</summary>
    /// <param name="source">Provider label without its expected answer.</param>
    /// <param name="attributes">Incoming squad attributes.</param>
    /// <param name="candidates">Allowed shortlist.</param>
    /// <param name="token">Cancels the review.</param>
    Task<ReviewAnswer> ReviewAsync(string source, IReadOnlyDictionary<string, string> attributes,
        IReadOnlyList<Hit> candidates, CancellationToken token);
}
