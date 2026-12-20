using Microsoft.Extensions.DependencyInjection;

using Playground.Abstractions.Experiments;
using Playground.Sports.Hosting;
using Playground.Sports.Reporting;
using Playground.Infrastructure.Storage;

using SealVector.Abstractions.Embeddings;
using SealVector.Resolution.Matching;

namespace Playground.Sports.Tests;

[Trait("Category", "Unit")]
public sealed class ExperimentTests
{
    [Theory]
    [InlineData("--study --compare --hybrid --review", 3, 0)]
    [InlineData("--study --refresh-extra --live", 0, 2)]
    [InlineData("--live", 0, 1)]
    public async Task StudyUsesOnlyTheRequestedSourcesAsync(string flags, int reads, int writes)
    {
        var plan = ExperimentArguments.Parse(flags.Split(' '));
        var store = new LeagueStore();
        using var output = new StringWriter();
        await ExperimentFactory.Create(store, output, plan).RunAsync(plan, default);
        Assert.Equal(reads, store.Reads);
        Assert.Equal(writes, store.Writes.Count);
        Assert.Contains("Man Utd", output.ToString());
        if (plan.Refresh)
        {
            Assert.Equal([0, 2], store.Writes);
        }
        if (plan.Study)
        {
            Assert.Contains("Translated to English", output.ToString());
            Assert.Contains("Synthetic player features", output.ToString());
        }
        if (plan.Review)
        {
            Assert.Contains("manual review required", output.ToString());
            Assert.Contains("Review tokens", output.ToString());
            Assert.Contains("players 1/1", output.ToString());
        }
    }

    [Fact]
    public async Task HostCapabilityMismatchesStopBeforeReadingTheCorpusAsync()
    {
        var store = new LeagueStore();
        var offline = ExperimentArguments.Parse([]);
        var live = ExperimentArguments.Parse(["--live"]);
        var runner = ExperimentFactory.Create(store, TextWriter.Null, offline);
        await Assert.ThrowsAsync<InvalidOperationException>(() => runner.RunAsync(live, default));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            runner.RunAsync(offline with { Review = true }, default));
        var hosted = ExperimentFactory.Create(store, TextWriter.Null, live);
        await Assert.ThrowsAsync<InvalidOperationException>(() => hosted.RunAsync(offline, default));
        Assert.Empty(store.Writes);
        Assert.Equal(0, store.Reads);
    }

    [Theory]
    [InlineData("One")]
    [InlineData("One| ")]
    public async Task TranslationAlignmentIsValidatedBeforeAnyPaidWorkAsync(string translations)
    {
        var plan = ExperimentArguments.Parse(["--study", "--refresh-extra"]);
        var store = new LeagueStore { Translations = translations.Split('|') };
        var runner = ExperimentFactory.Create(store, TextWriter.Null, plan);
        await Assert.ThrowsAsync<InvalidDataException>(() => runner.RunAsync(plan, default));
        Assert.Empty(store.Writes);
        Assert.Equal(0, store.Reads);
    }

    [Theory]
    [InlineData("--live", true)]
    [InlineData("--review", false)]
    [InlineData("--study", false)]
    public void RegistrationSelectsOnlyTheRequiredProvider(string argument, bool embeddings)
    {
        using var host = Composition.Build(ExperimentArguments.Parse([argument]));
        var services = host.Services.GetRequiredService<IServiceProviderIsService>();
        Assert.Equal(embeddings, services.IsService(typeof(IEmbeddingProvider)));
        Assert.IsType<SportsStore>(host.Services.GetRequiredService<ISportsStore>());
        Assert.IsType<TextExperimentReport>(host.Services.GetRequiredService<IExperimentReport>());
    }
}
