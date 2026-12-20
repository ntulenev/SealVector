using System.Diagnostics;

using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Playground.Hosting;

using SealVector.Abstractions.Search;
using SealVector.Models.Collections;
using SealVector.Models.Search;

namespace Playground.Tests;

[Trait("Category", "Unit")]
public sealed class SearchMetricsTests : ISearchService
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RecordsSuccessFailureAndCancellationWithOrWithoutListenersAsync(bool trace)
    {
        var activities = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => trace && source.Name == MeasuredSearch.SOURCE,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activities.Add
        };
        ActivitySource.AddActivityListener(listener);
        using var factory = LoggerFactory.Create(b => b.SetMinimumLevel(LogLevel.Information));
        ISearchService service = new MeasuredSearch(this, factory.CreateLogger<MeasuredSearch>());
        var name = new CollectionName("teams");
        var query = new VectorQuery("Leeds", null, 2) { Hybrid = true };
        Assert.True((await service.SearchAsync(name, query, default)).CacheHit);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SearchAsync(name, new("Unknown", null, 2), default));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.SearchAsync(name, query, new CancellationToken(true)));
        Assert.Equal(trace ? 3 : 0, activities.Count);
        if (trace)
        {
            Assert.Equal("hybrid", activities[0].GetTagItem("search.mode"));
            Assert.Equal(ActivityStatusCode.Error, activities[1].Status);
            Assert.Equal(ActivityStatusCode.Unset, activities[2].Status);
        }
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task CompositionHonorsIndependentReviewAndVectorFlagsAsync(bool live, bool review)
    {
        await using var app = Composition.Build(
            [$"--EnableReview={review}", $"--EnableOpenAI={live}", $"--EnableTelemetry={live}",
                "--OPENAI_API_KEY=local-test"]);
        var paths = ((IEndpointRouteBuilder)app).DataSources.SelectMany(s => s.Endpoints)
            .OfType<RouteEndpoint>().Select(endpoint => endpoint.RoutePattern.RawText).ToArray();
        Assert.Contains("/api/labels", paths);
        Assert.Contains("/api/resolution", paths);
        var registry = app.Services.GetRequiredService<IServiceProviderIsService>();
        Assert.Equal(review, registry.IsService(typeof(Microsoft.Extensions.AI.IChatClient)));
        Assert.IsType<MeasuredSearch>(app.Services.GetRequiredService<ISearchService>());
    }

    Task<SearchResult> ISearchService.SearchAsync(CollectionName name, VectorQuery query, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!query.Hybrid)
        {
            throw new InvalidOperationException();
        }
        return Task.FromResult(new SearchResult([], TimeSpan.Zero, TimeSpan.Zero, 0) { CacheHit = true });
    }
}
