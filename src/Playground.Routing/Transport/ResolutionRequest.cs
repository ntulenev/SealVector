using SealVector.Resolution.Contracts.Roster;

namespace Playground.Routing.Transport;

/// <summary>
/// A provider label submitted for matching.
/// </summary>
/// <param name="Text">
/// Incoming label.
/// </param>
/// <param name="Squad">
/// Known squad attributes.
/// </param>
internal sealed record ResolutionRequest(
    string Text,
    SquadRequest Squad);
