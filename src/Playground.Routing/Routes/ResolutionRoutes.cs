using Playground.Routing.Transport;

using SealVector.Resolution.Contracts.Matching;
using SealVector.Resolution.Contracts.Roster;

namespace Playground.Routing.Routes;

/// <summary>
/// Translates team labels and resolution decisions at the HTTP boundary.
/// </summary>
internal static class ResolutionRoutes
{
    /// <summary>
    /// Registers the endpoint for matching an incoming team label to a known squad.
    /// </summary>
    /// <param name="app">
    /// Playground application receiving the routes.
    /// </param>
    internal static void MapResolution(this WebApplication app) => app.MapPost(PATH, ResolveAsync);

    private static async Task<ResolutionResponse> ResolveAsync(ResolutionRequest input, ITeamResolution service,
        CancellationToken token, bool review = false)
    {
        ArgumentNullException.ThrowIfNull(input.Squad);
        var squad = input.Squad;
        var source = new TeamLabel(input.Text, Squad.FromFields(squad.Sport, squad.Country, squad.Gender, squad.Age));
        var result = await service.ResolveAsync(source, review, token);
        var candidates = result.Candidates.Select(candidate => new CandidateResponse(
            SearchRoutes.ToResponse(candidate.Hit), candidate.Eligible, candidate.Conflicts)).ToArray();
        return new ResolutionResponse(result.Confirmed?.Value, candidates, result.Tokens, service.CanReview,
            result.Review?.Team?.Value, result.Review?.Requested ?? false, result.Review?.Usage.Input ?? 0,
            result.Review?.Usage.Output ?? 0);
    }

    /// <summary>
    /// Identifies the team resolution endpoint for routing and error handling.
    /// </summary>
    internal const string PATH = "/api/resolution";
}
