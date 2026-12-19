namespace Playground.Routing.Transport;

/// <summary>
/// Optional source attributes for team matching.
/// </summary>
/// <param name="Sport">
/// Name of the sport.
/// </param>
/// <param name="Country">
/// Competition country.
/// </param>
/// <param name="Gender">
/// Gender category.
/// </param>
/// <param name="Age">
/// Age group.
/// </param>
internal sealed record SquadRequest(
    string? Sport,
    string? Country,
    string? Gender,
    string? Age);
