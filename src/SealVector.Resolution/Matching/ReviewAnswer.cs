using SealVector.Resolution.Contracts.Matching;

namespace SealVector.Resolution.Matching;

/// <summary>
/// Untrusted proposed link and reported token counts.
/// </summary>
/// <param name="Id">
/// Proposed record identifier, or null on abstention.
/// </param>
/// <param name="Usage">
/// Prompt and completion counts, including abstentions.
/// </param>
internal sealed record ReviewAnswer(string? Id, ReviewUsage Usage);
