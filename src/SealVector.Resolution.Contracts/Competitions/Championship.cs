using SealVector.Resolution.Contracts.Roster;

namespace SealVector.Resolution.Contracts.Competitions;

/// <summary>
/// One sports competition in the search corpus.
/// </summary>
/// <param name="Id">
/// Competition key.
/// </param>
/// <param name="Text">
/// Competition title.
/// </param>
/// <param name="Sport">
/// Sport played.
/// </param>
/// <param name="Format">
/// Competition format.
/// </param>
internal sealed record Championship(ChampionshipId Id, string Text, SportName Sport, CompetitionFormat Format);
