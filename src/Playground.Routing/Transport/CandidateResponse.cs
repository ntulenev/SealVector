using SealVector.Models.Search;
using SealVector.Transport.Wire;

namespace Playground.Routing.Transport;

/// <summary>
/// Evidence for an individual team in the shortlist.
/// </summary>
/// <param name="Hit">
/// Candidate and ranking scores.
/// </param>
/// <param name="Eligible">
/// Whether all squad attributes agree.
/// </param>
/// <param name="Conflicts">
/// Names of conflicting attributes.
/// </param>
internal sealed record CandidateResponse(
    HitResponse Hit,
    bool Eligible,
    IReadOnlyList<string> Conflicts);
