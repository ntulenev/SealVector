using SealVector.Resolution.Contracts.Roster;

namespace SealVector.Resolution.Contracts.Matching;

/// <summary>
/// Records only a verified team key and the usage of an optional review.
/// </summary>
/// <param name="Team">
/// Confirmed or shortlisted team, or null when the match remains unresolved.
/// </param>
/// <param name="Requested">
/// Whether the decision required a reviewer.
/// </param>
/// <param name="Usage">
/// Prompt and completion counts, including abstentions.
/// </param>
internal sealed record ReviewDecision(TeamId? Team, bool Requested, ReviewUsage Usage)
{
    /// <summary>
    /// Limits the number of ranked candidates presented for review.
    /// </summary>
    internal const int SHORTLIST = 5;
}
