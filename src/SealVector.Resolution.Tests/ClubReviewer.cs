using Sports;

namespace SealVector.Resolution.Tests;

internal sealed class ClubReviewer : ITeamReviewer
{
    public Task<ReviewAnswer> ReviewAsync(TeamLabel source, IReadOnlyList<Hit> candidates, CancellationToken token)
    {
        var team = Assert.Single(candidates);
        Assert.Equal("mun", team.Id);
        return Task.FromResult(new ReviewAnswer(team.Id, new(5, 1)));
    }
}
