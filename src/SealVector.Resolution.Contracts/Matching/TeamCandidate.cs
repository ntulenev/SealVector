using System.Collections.Immutable;

using SealVector.Models.Search;

namespace SealVector.Resolution.Contracts.Matching;

/// <summary>
/// One possible canonical team with its ranking and eligibility evidence.
/// </summary>
/// <param name="Hit">
/// Vector and lexical scores.
/// </param>
/// <param name="Eligible">
/// Both squads are complete and agree on every identity attribute.
/// </param>
/// <param name="Conflicts">
/// Names of supplied attributes that disagree with the target.
/// </param>
internal sealed record TeamCandidate(Hit Hit, bool Eligible, ImmutableArray<string> Conflicts);
