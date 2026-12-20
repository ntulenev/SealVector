using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using SealVector.Abstractions.Search;
using SealVector.Embeddings;
using SealVector.Models.Collections;
using SealVector.Models.Search;
using SealVector.Resolution.Adapters;
using SealVector.Resolution.Contracts.Roster;
using SealVector.Resolution.Hosting;
using SealVector.Resolution.Matching;

namespace SealVector.Resolution.Tests;

[Trait("Category", "Unit")]
public sealed class ResolverTests : ISearchService
{
    [Theory]
    [InlineData(true, "Man Utd", "mun")]
    [InlineData(false, "Manchester Red", null)]
    [InlineData(true, "Manchester Red", null)]
    public async Task ConflictsNeverReachTheReviewerAsync(bool review, string label, string? expected)
    {
        var reviewer = new ClubReviewer();
        var resolver = ResolverFactory.Create(this, reviewer);
        Assert.True(resolver.CanReview);
        var result = await resolver.ResolveAsync(new(label, _squad), review, default);
        Assert.Equal(expected, result.Confirmed?.Value);
        Assert.Equal(9, result.Tokens);
        Assert.Equal("age", Assert.Single(result.Candidates.Last().Conflicts));
        Assert.False(result.Candidates.Last().Eligible);
        Assert.Equal(review && expected == null ? "mun" : null, result.Review?.Team?.Value);
    }

    [Fact]
    public async Task DisabledReviewIsRejectedBeforeSearchingAsync()
    {
        var resolver = ResolverFactory.Create(this);
        Assert.False(resolver.CanReview);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            resolver.ResolveAsync(new("Man Utd", _squad), true, default));
    }

    [Fact]
    public async Task RegistrationResolvesTheConfiguredChatAdapterWithoutCallingItAsync()
    {
        var services = new ServiceCollection();
        services.AddSingleton(Options.Create(new OpenAiOptions { ApiKey = "test-key" }));
        services.AddTeamReview();
        await using var container = services.BuildServiceProvider();
        Assert.IsType<ChatTeamReviewer>(container.GetRequiredService<ITeamReviewer>());
    }

    Task<SearchResult> ISearchService.SearchAsync(CollectionName name, VectorQuery query, CancellationToken token)
    {
        Assert.True(query.Hybrid);
        Assert.Equal("teams", name.Value);
        var senior = new Hit("mun", "Manchester United", _squad.Attributes(), 1);
        var junior = senior with { Id = "mun-u19", Metadata = senior.Metadata.SetItem("age", "U19") };
        return Task.FromResult(new SearchResult([senior, junior], TimeSpan.Zero, TimeSpan.Zero, 9));
    }

    private readonly Squad _squad = Squad.FromFields("Football", "England", "Men", "Senior");
}
