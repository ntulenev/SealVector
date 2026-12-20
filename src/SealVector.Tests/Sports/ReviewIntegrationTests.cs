using System.Text.Json;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Playground.Abstractions.Experiments;
using Playground.Sports;

using SealVector.Abstractions.Embeddings;
using SealVector.Resolution.Contracts.Matching;
using SealVector.Resolution.Contracts.Roster;
using SealVector.Tests.Hosting;

namespace SealVector.Tests.Sports;

[Trait("Category", "Integration")]
public sealed class ReviewIntegrationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BundledReplaySendsOnlyCompatibleCandidatesThroughTheHostAsync(bool hybrid)
    {
        var plan = ExperimentArguments.Parse(hybrid ? ["--review", "--hybrid"] : ["--review"]);
        Assert.Equal(hybrid, plan.Hybrid);
        var cache = Path.Join(Path.GetTempPath(), Path.GetRandomFileName());
        var services = new ServiceCollection();
        global::Playground.Sports.Hosting.Composition.Register(services, plan, "test-key");
        services.RemoveAll<ISportsStore>();
        services.AddSingleton(_ => SportsStoreFactory.Create(AppContext.BaseDirectory, cache));
        services.RemoveAll<IChatClient>();
        var messages = new List<string>();
        services.AddSingleton<IChatClient>(_ => new ReviewChatClient(prompt =>
        {
            messages.Add(prompt.Single(message => message.Role == ChatRole.User).Text);
            if (messages.Count > 1)
            {
                return "NONE";
            }
            using var document = JsonDocument.Parse(messages[0]);
            return document.RootElement.GetProperty("candidates")[0].GetProperty("Id").GetString()!;
        }));
        await using var container = services.BuildServiceProvider();
        Assert.Empty(container.GetServices<IEmbeddingProvider>());
        var runner = container.GetRequiredService<IExperimentRunner>();
        await runner.RunAsync(plan, default);
        var corpus = await container.GetRequiredService<ISportsStore>().LoadCorpusAsync(default);
        Assert.NotEmpty(messages);
        foreach (var payload in messages)
        {
            using var document = JsonDocument.Parse(payload);
            var prompt = document.RootElement;
            var squad = Squad.From(prompt.GetProperty("Metadata").Deserialize<Dictionary<string, string>>()!);
            Assert.True(squad.Complete);
            var candidates = prompt.GetProperty("candidates");
            Assert.InRange(candidates.GetArrayLength(), 1, ReviewDecision.SHORTLIST);
            foreach (var candidate in candidates.EnumerateArray())
            {
                var id = candidate.GetProperty("Id").GetString();
                Assert.Equal(squad, corpus.Teams.Single(team => team.Id.Value == id).Squad);
            }
        }
        Assert.False(Directory.Exists(cache));
    }
}
