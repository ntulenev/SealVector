using Sports;

namespace SealVector.Resolution.Tests;

internal static class ResolverFactory
{
    internal static ITeamResolution Create(ISearchService search, params ITeamReviewer[] reviewers) =>
        new TeamResolver(search, reviewers);
}
