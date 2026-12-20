using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using Playground.Abstractions.Experiments;
using Playground.Abstractions.Fixtures;
using Playground.Sports;

using SealVector.Abstractions.Collections;
using SealVector.Abstractions.Embeddings;
using SealVector.Embeddings.Protocol;
using SealVector.Resolution.Contracts.Matching;
using SealVector.Resolution.Matching;

namespace SealVector.Tests.Architecture;

[Trait("Category", "Architecture")]
public sealed class CompositionTests
{
    [Theory]
    [InlineData("--review", false, true)]
    [InlineData("--live", true, false)]
    [InlineData("--study", false, false)]
    public void CommandLineHostRegistersOnlyRequestedClientsWithoutCreatingThem(
        string option, bool embeddings, bool chat)
    {
        using var host = global::Playground.Sports.Hosting.Composition.Build(ExperimentArguments.Parse([option]));
        var registrations = host.Services.GetRequiredService<IServiceProviderIsService>();
        Assert.Equal(embeddings, registrations.IsService(typeof(IEmbeddingProvider)));
        Assert.Equal(chat, registrations.IsService(typeof(IChatClient)));
    }

    [Theory]
    [InlineData("--study", false, false)]
    [InlineData("--live", true, false)]
    [InlineData("--refresh-extra", true, false)]
    [InlineData("--review", false, true)]
    [InlineData("--live --review", true, true)]
    public async Task SportsResolvesOnlyRequestedCapabilitiesAsync(string flags, bool embeddings, bool chat)
    {
        var builder = Host.CreateApplicationBuilder();
        var plan = ExperimentArguments.Parse(flags.Split(' '));
        global::Playground.Sports.Hosting.Composition.Register(builder.Services, plan, "offline-test-key");
        using var host = builder.Build();
        await host.StartAsync();
        try
        {
            var services = host.Services;
            Assert.Equal(embeddings, services.GetServices<IEmbeddingProvider>().Any());
            Assert.Equal(embeddings, services.GetServices<IEmbeddingDecoder>().Any());
            Assert.Equal(chat, services.GetServices<IChatClient>().Any());
            Assert.Equal(chat, services.GetServices<ITeamReviewer>().Any());
            Assert.Equal(chat, services.GetServices<ITeamReviewPolicy>().Any());
            Assert.Equal(chat, services.GetServices<IReviewEvaluation>().Any());
            AssertOwner<IExperimentEvaluation>(services, LOGIC);
            AssertOwner<IExperimentStudy>(services, LOGIC);
            AssertOwner<IExperimentRunner>(services, LOGIC);
            AssertOwner<ISportsStore>(services, INFRASTRUCTURE);
            Assert.Same(services.GetRequiredService<ISportsStore>(), services.GetRequiredService<ISportsStore>());
            Assert.NotSame(services.GetRequiredService<IExperimentRunner>(),
                services.GetRequiredService<IExperimentRunner>());
        }
        finally
        {
            await host.StopAsync();
        }
    }

    [Theory]
    [InlineData("--live")]
    [InlineData("--review")]
    public async Task SportsRejectsMissingCredentialsOnStartupAsync(string flag)
    {
        var builder = Host.CreateApplicationBuilder();
        global::Playground.Sports.Hosting.Composition.Register(builder.Services,
            ExperimentArguments.Parse([flag]), null);
        using var host = builder.Build();
        await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync());
    }

    [Fact]
    public async Task WebCatalogAndCapturedVectorsAreSharedOnlyWithinTheirHostAsync()
    {
        await using var first = OfflineWebHost();
        await using var second = OfflineWebHost();
        using var scope = first.Services.CreateScope();
        AssertOwner<IEmbeddingProvider>(first.Services, LOGIC);
        AssertOwner<ICatalogSeed>(first.Services, LOGIC);
        AssertOwner<ISeedSource>(first.Services, INFRASTRUCTURE);
        AssertOwner<ICapturedEmbeddings>(first.Services, INFRASTRUCTURE);
        var catalog = first.Services.GetRequiredService<IVectorCatalog>();
        Assert.Same(catalog, scope.ServiceProvider.GetRequiredService<IIndexLookup>());
        Assert.NotSame(catalog, second.Services.GetRequiredService<IVectorCatalog>());
        var replay = first.Services.GetRequiredService<ICapturedEmbeddings>();
        Assert.Same(replay, scope.ServiceProvider.GetRequiredService<ICapturedEmbeddings>());
        Assert.NotSame(replay, second.Services.GetRequiredService<ICapturedEmbeddings>());
        Assert.Empty(first.Services.GetServices<IEmbeddingDecoder>());
        var provider = first.Services.GetRequiredService<IEmbeddingProvider>();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            provider.GenerateAsync(replay.Space, "Unknown Athletic", default));
        Assert.Single((await provider.GenerateAsync(replay.Space, "Man Utd", default)).Vectors);
    }

    [Fact]
    public async Task OfflineRunnerRejectsALivePlanBeforeReadingDataAsync()
    {
        using var host = global::Playground.Sports.Hosting.Composition.Build(ExperimentArguments.Parse([]));
        var runner = host.Services.GetRequiredService<IExperimentRunner>();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            runner.RunAsync(ExperimentArguments.Parse(["--live"]), default));
    }

    private static WebApplication OfflineWebHost()
    {
        var builder = WebApplication.CreateBuilder(["--EnableOpenAI=false"]);
        global::Playground.Hosting.Composition.Register(builder);
        return builder.Build();
    }

    private static void AssertOwner<T>(IServiceProvider services, string assembly) where T : class
    {
        var instance = Assert.Single(services.GetServices<T>());
        Assert.Equal(assembly, instance.GetType().Assembly.GetName().Name);
        Assert.Null(services.GetService(instance.GetType()));
    }

    private const string LOGIC = "Playground.Logic";
    private const string INFRASTRUCTURE = "Playground.Infrastructure";
}
