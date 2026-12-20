using SealVector.Resolution.Contracts.Roster;

namespace SealVector.Resolution.Roster;

/// <summary>
/// A player assigned to a specific squad.
/// </summary>
/// <param name="Id">
/// Player key.
/// </param>
/// <param name="Text">
/// Display name.
/// </param>
/// <param name="Team">
/// Current team key.
/// </param>
/// <param name="Position">
/// Playing role.
/// </param>
internal sealed record Player(PlayerId Id, string Text, TeamId Team, PlayerPosition Position);
