using System.Collections.Immutable;

using SealVector.Resolution.Contracts.Roster;

namespace SealVector.Resolution.Contracts.Matching;

/// <summary>
/// Separates deterministic links from validated suggestions for the operator.
/// </summary>
/// <param name="Confirmed">
/// Unique compatible exact name or registered alias.
/// </param>
/// <param name="Candidates">
/// Ranked teams with conflicting fields listed individually.
/// </param>
/// <param name="Review">
/// Optional chat proposal and usage.
/// </param>
/// <param name="Tokens">
/// Input tokens billed for embedding the label.
/// </param>
internal sealed record TeamResolution(TeamId? Confirmed, ImmutableArray<TeamCandidate> Candidates,
    ReviewDecision? Review, int Tokens);
