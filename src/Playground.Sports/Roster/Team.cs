using SealVector.Resolution.Contracts.Roster;

namespace Playground.Sports.Roster;

/// <summary>
/// A canonical squad with a stable identity.
/// </summary>
/// <param name="Id">
/// Team key.
/// </param>
/// <param name="Text">
/// Canonical label.
/// </param>
/// <param name="Squad">
/// Identity attributes.
/// </param>
internal sealed record Team(TeamId Id, string Text, Squad Squad);
