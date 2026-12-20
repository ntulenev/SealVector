using System.Text;
using System.Text.Json;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

using Playground.Routing.Routes;

using SealVector.Abstractions.Analysis;
using SealVector.Abstractions.Collections;
using SealVector.Abstractions.Embeddings;
using SealVector.Abstractions.Search;
using SealVector.Resolution.Contracts.Matching;

namespace Playground.Routing.Tests;

[Trait("Category", "Unit")]
public sealed class RouteTests : IAsyncDisposable
{
    public RouteTests()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddSingleton<ICollectionService>(_services);
        builder.Services.AddSingleton<IEmbeddingInfoService>(_services);
        builder.Services.AddSingleton<IRecordService>(_services);
        builder.Services.AddSingleton<IImportService>(_services);
        builder.Services.AddSingleton<IInteractiveAnalysis>(_services);
        builder.Services.AddSingleton<ICollectionAnalysis>(_services);
        builder.Services.AddSingleton<ISearchService>(_services);
        builder.Services.AddSingleton<ITeamResolution>(_services);
        _app = builder.Build();
        _app.MapCollections();
        _app.MapResolution();
    }

    [Theory]
    [InlineData("GET", "", "", "teams")]
    [InlineData("GET", "/{name}/embedding", "", "hasReplay")]
    [InlineData("GET", "/{name}/projection", "", "mun")]
    [InlineData("GET", "/{name}/benchmarks", "", "Flat")]
    [InlineData("GET", "/{name}/records", "", "United")]
    [InlineData("GET", "/{name}/record", "", "vector")]
    [InlineData("POST", "/{name}/projection", "[1,0]", "query")]
    [InlineData("POST", "/{name}/records", """[{"id":"mun","text":"United"}]""", "7")]
    [InlineData("POST", "/{name}/search", """{"text":"United","explain":true,"hybrid":true}""", "combined")]
    [InlineData("POST", "/{name}/search", """{"text":"United"}""", "score")]
    public async Task MapsTypedResultsAsync(string method, string path, string body, string expected)
    {
        var response = await InvokeAsync(method, ROOT + path, body);
        Assert.Equal(200, response.Status);
        Assert.Contains(expected, response.Text);
    }

    [Fact]
    public async Task DistinguishesAbsentDocumentsAndCollectionsAsync()
    {
        const string SPEC = """{"space":{"model":"league","dimensions":2}}""";
        Assert.Equal(204, (await InvokeAsync("PUT", COLLECTION, SPEC)).Status);
        Assert.Equal(204, (await InvokeAsync("DELETE", COLLECTION)).Status);
        Assert.Equal(404, (await InvokeAsync("DELETE", COLLECTION, name: "missing")).Status);
        Assert.Equal(204, (await InvokeAsync("DELETE", RECORD)).Status);
        Assert.Equal(404, (await InvokeAsync("DELETE", RECORD, query: "?id=missing")).Status);
        Assert.Equal(404, (await InvokeAsync("GET", RECORD, query: "?id=missing")).Status);
        Assert.Contains("United", (await InvokeAsync("GET", "/api/labels")).Text);
    }

    [Fact]
    public async Task MissingSquadIsRejectedBeforeMatchingAsync()
    {
        var response = await InvokeAsync("POST", ResolutionRoutes.PATH, """{"text":"Leeds","squad":null}""");
        Assert.Equal(400, response.Status);
    }

    [Theory]
    [InlineData(true, "United", 23, "mun")]
    [InlineData(true, "Unknown", 23, null)]
    [InlineData(false, "United", 0, null)]
    public async Task ResolutionMapsOnlyRequestedReviewUsageAsync(bool review, string text, int expected,
        string? suggested)
    {
        var body = JsonSerializer.Serialize(new
        {
            text,
            squad = new { sport = "Football", country = "England", age = "Senior", gender = "Men" }
        });
        var response = await InvokeAsync("POST", ResolutionRoutes.PATH, body, query: $"?review={review}");
        using var json = JsonDocument.Parse(response.Text);
        Assert.Equal(expected, json.RootElement.GetProperty("inputTokens").GetInt32());
        Assert.Equal(review, json.RootElement.GetProperty("reviewed").GetBoolean());
        Assert.Equal(suggested, json.RootElement.GetProperty("suggested").GetString());
    }

    [Fact]
    public async Task FailureMappingProtectsUpstreamDetailsAndHonorsCancellationAsync()
    {
        await CheckAsync(new ArgumentException(), 400);
        await CheckAsync(new KeyNotFoundException(), 404);
        await CheckAsync(new InvalidOperationException(), 409);
        await CheckAsync(new HttpRequestException("secret"), 502);
        await CheckAsync(new HttpRequestException("secret"), 502, ResolutionRoutes.PATH);
        await CheckAsync(new InvalidDataException("secret"), 502);
        await CheckAsync(new JsonException("secret"), 502);
        var timeout = new OperationCanceledException("secret", new TimeoutException());
        await CheckAsync(timeout, 502);
        await Assert.ThrowsAsync<OperationCanceledException>(() => CheckAsync(timeout, 0, canceled: true));
        await Assert.ThrowsAsync<OperationCanceledException>(() => CheckAsync(new OperationCanceledException(), 0));
        await Assert.ThrowsAsync<IOException>(() => CheckAsync(new IOException(), 0, ResolutionRoutes.PATH));
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private async Task CheckAsync(Exception error, int status, string path = ROOT, bool canceled = false)
    {
        var context = new DefaultHttpContext { RequestServices = _app.Services };
        context.Request.Path = path;
        context.RequestAborted = new CancellationToken(canceled);
        using var body = new MemoryStream();
        context.Response.Body = body;
        await ApiErrors.HandleAsync(context, _ => throw error);
        Assert.Equal(status, context.Response.StatusCode);
        Assert.DoesNotContain("secret", Encoding.UTF8.GetString(body.ToArray()));
    }

    private async Task<(int Status, string Text)> InvokeAsync(string method, string pattern,
        string body = "", string name = "teams", string query = "?id=mun")
    {
        var endpoint = ((IEndpointRouteBuilder)_app).DataSources.SelectMany(s => s.Endpoints)
            .OfType<RouteEndpoint>().Single(e => e.RoutePattern.RawText!.TrimEnd('/') == pattern
                && e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Contains(method));
        var context = new DefaultHttpContext { RequestServices = _app.Services };
        context.Request.Method = method;
        context.Request.RouteValues["name"] = name;
        context.Request.QueryString = new(query);
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(body));
        if (input.Length > 0)
        {
            context.Features.Set<IHttpRequestBodyDetectionFeature>(_services);
            context.Request.Body = input;
            context.Request.ContentType = "application/json";
        }
        using var result = new MemoryStream();
        context.Response.Body = result;
        await ApiErrors.HandleAsync(context, endpoint.RequestDelegate!);
        return (context.Response.StatusCode, Encoding.UTF8.GetString(result.ToArray()));
    }

    private const string ROOT = "/api/collections";
    private const string COLLECTION = ROOT + "/{name}";
    private const string RECORD = COLLECTION + "/record";
    private readonly LeagueServices _services = new();
    private readonly WebApplication _app;
}
