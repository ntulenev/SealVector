using Sports;

namespace Playground;

/// <summary>
/// Exposes team matching independently of the evaluation dataset.
/// </summary>
internal static class ResolutionRoutes
{
    internal static void MapResolution(this WebApplication app)
    {
        app.MapPost(PATH, ResolveAsync);
    }

    private static async Task<IResult> ResolveAsync(TeamLabel source, ITeamResolution service,
        CancellationToken token, bool review = false)
    {
        var result = await service.ResolveAsync(source, review, token);
        return Results.Ok(new
        {
            Confirmed = result.Confirmed?.Value,
            result.Candidates,
            result.Tokens,
            service.CanReview,
            Suggested = result.Review?.Team?.Value,
            Reviewed = result.Review?.Requested ?? false,
            InputTokens = result.Review?.InputTokens ?? 0,
            OutputTokens = result.Review?.OutputTokens ?? 0
        });
    }

    internal const string PATH = "/api/resolution";
}
