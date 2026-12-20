using SealVector.Abstractions.Search;
using SealVector.Resolution.Contracts.Matching;
using SealVector.Resolution.Matching;

namespace SealVector.Resolution.Tests;

internal static class ResolverFactory
{
    internal static ITeamResolution Create(ISearchService search, params ITeamReviewer[] reviewers) =>
        new TeamResolver(search, reviewers.Select(CreateReview));

    private static ITeamReviewPolicy CreateReview(ITeamReviewer reviewer) => new Review(reviewer);
}
