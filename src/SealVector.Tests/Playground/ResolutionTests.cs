using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Playground;
using Playground.Routing.Transport;

using SealVector.Abstractions.Embeddings;
using SealVector.Embeddings;
using SealVector.Tests.Embeddings;
using SealVector.Tests.Sports;

namespace SealVector.Tests.Playground;

[Trait("Category", "Integration")]
public sealed class ResolutionTests
{
    [Fact]
    public async Task TeamResolutionPreservesTheOriginalSpellingForAnIndependentProviderAsync()
    {
        var provider = ProviderFactory.Create(out var recorder);
        await using var application = new WebApplicationFactory<PlaygroundHost>();
        await using var factory = application.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddSingleton<IEmbeddingProvider>(provider)));
        using var http = factory.CreateClient();
        var input = new ResolutionRequest("Bayern München", new("Football", "Germany", "Men", "Senior"));
        using var response = await http.PostAsJsonAsync(PATH, input);
        response.EnsureSuccessStatusCode();
        Assert.Equal([input.Text], recorder.Inputs);
    }

    [Theory]
    [InlineData("Man Utd", "England", "mun")]
    [InlineData("Bayern München", "Germany", "bay")]
    [InlineData("United", "England", null)]
    [InlineData("Man Utd", null, null)]
    public async Task OfflineResolutionShowsEvidenceAndRejectsPaidReviewAsync(string text, string? country,
        string? expected)
    {
        await using var application = new WebApplicationFactory<PlaygroundHost>();
        using var http = application.CreateClient();
        var input = new ResolutionRequest(text, new("Football", country, "Men", "Senior"));
        using var response = await http.PostAsJsonAsync(PATH, input);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(expected, result.GetProperty("confirmed").GetString());
        Assert.False(result.GetProperty("canReview").GetBoolean());
        Assert.Equal(0, result.GetProperty("tokens").GetInt32());
        var candidates = result.GetProperty("candidates").EnumerateArray().ToArray();
        var youth = candidates.Single(item => item.GetProperty("hit").GetProperty("id").GetString() == "mun-21");
        Assert.False(youth.GetProperty("eligible").GetBoolean());
        Assert.Contains("age", youth.GetProperty("conflicts").EnumerateArray().Select(c => c.GetString()));
        using var disabled = await http.PostAsJsonAsync(REVIEW, input);
        Assert.Equal(HttpStatusCode.Conflict, disabled.StatusCode);
    }

    [Theory]
    [InlineData("mun", "mun")]
    [InlineData("mun-21", null)]
    [InlineData("NONE", null)]
    public async Task ExplicitReviewCanOnlySuggestAnEligibleCandidateAsync(string reply, string? expected)
    {
        var requests = 0;
        await using var application = new WebApplicationFactory<PlaygroundHost>();
        await using var factory = Hosted(application, messages =>
        {
            requests++;
            var payload = messages.Single(m => m.Role == ChatRole.User).Text;
            Assert.DoesNotContain("mun-21", payload);
            Assert.DoesNotContain("mun-w", payload);
            Assert.DoesNotContain("expected", payload, StringComparison.OrdinalIgnoreCase);
            return reply;
        });
        using var http = factory.CreateClient();
        var input = new ResolutionRequest("Man Utd", new("Football", "England", "Men", "Senior"));
        using var confirmed = await http.PostAsJsonAsync(REVIEW, input);
        confirmed.EnsureSuccessStatusCode();
        Assert.Equal(0, requests);
        using var response = await http.PostAsJsonAsync(REVIEW, input with { Text = "Manchestr United" });
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("reviewed").GetBoolean());
        Assert.Null(result.GetProperty("confirmed").GetString());
        Assert.Equal(expected, result.GetProperty("suggested").GetString());
        Assert.Equal(23, result.GetProperty("inputTokens").GetInt32());
        Assert.Equal(1, requests);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FailedReviewKeepsTransportDetailsPrivateAsync(bool providerError)
    {
        await using var application = new WebApplicationFactory<PlaygroundHost>();
        await using var factory = Hosted(application, _ => throw (providerError
            ? (Exception)new System.ClientModel.ClientResultException("private")
            : new HttpRequestException("private")));
        using var http = factory.CreateClient();
        var input = new ResolutionRequest("United", new("Football", "England", "Men", "Senior"));
        using var result = await http.PostAsJsonAsync(REVIEW, input);
        Assert.Equal(HttpStatusCode.BadGateway, result.StatusCode);
        Assert.DoesNotContain("private", await result.Content.ReadAsStringAsync());
    }

    private static WebApplicationFactory<PlaygroundHost> Hosted(WebApplicationFactory<PlaygroundHost> application,
        Func<IReadOnlyList<ChatMessage>, string> respond) => application.WithWebHostBuilder(builder =>
    {
        builder.UseSetting("EnableReview", "true");
        builder.UseSetting(OpenAiOptions.KEY, "test-key");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IChatClient>();
            services.AddSingleton<IChatClient>(_ => new ReviewChatClient(respond));
        });
    });

    private const string PATH = "/api/resolution";
    private const string REVIEW = PATH + "?review=true";
}
