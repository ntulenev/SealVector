using System.Text.Json;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Playground.Abstractions.Experiments;
using Playground.Models.Experiments;
using Playground.Sports;
using Playground.Sports.Matching;

using SealVector.Abstractions.Embeddings;
using SealVector.Embeddings;
using SealVector.Models.Embeddings;
using SealVector.Tests.Embeddings;
using SealVector.Tests.Hosting;

namespace SealVector.Tests.Sports;

[Trait("Category", "Integration")]
public sealed class ExperimentIntegrationTests : IDisposable
{
    [Fact]
    public async Task LiveHostCannotSilentlyChangeToAnOfflinePlanAsync()
    {
        await using var container = Build(ExperimentArguments.Parse(["--live"]), out var provider);
        var runner = container.GetRequiredService<IExperimentRunner>();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            runner.RunAsync(ExperimentArguments.Parse([]), default));
        Assert.Null(provider.Last);
        Assert.Empty(_folder.GetFiles());
    }

    [Fact]
    public async Task LiveComparisonPersistsEachSpaceWithTheOriginalRosterOrderAsync()
    {
        var plan = ExperimentArguments.Parse(["--live", "--compare"]);
        await using var container = Build(plan, out var provider);
        var store = container.GetRequiredService<ISportsStore>();
        var labels = (await store.LoadCorpusAsync(default)).Labels();
        await container.GetRequiredService<IExperimentRunner>().RunAsync(plan, default);
        Assert.Equal(labels, provider.Inputs);
        VectorSpace[] expected = [new(OpenAiOptions.SMALL, 256), new(OpenAiOptions.SMALL, 512),
            new(OpenAiOptions.SMALL, 1536), new(OpenAiOptions.LARGE, 256)];
        Assert.Equal(expected[^1], provider.Last);
        Assert.Equal(expected.Length, _folder.GetFiles().Length);
        foreach (var space in expected)
        {
            var batch = await store.ReadAsync(space, labels, default, default);
            Assert.Equal(3, batch.InputTokens);
            Assert.Equal(labels.Select(label => (float)label.Length), batch.Vectors.Select(vector => vector[^1]));
        }
    }

    [Fact]
    public async Task StudyReplaysBaseVectorsAndKeepsPrivateTranslationsOutOfTheExtraCacheAsync()
    {
        var plan = ExperimentArguments.Parse(["--study", "--refresh-extra"]);
        await using var container = Build(plan, out var provider);
        var store = container.GetRequiredService<ISportsStore>();
        var corpus = await store.LoadCorpusAsync(default);
        var translations = corpus.Teams.Select(team => $"Private label {team.Id.Value}").ToArray();
        await File.WriteAllTextAsync(Translations, JsonSerializer.Serialize(translations));
        await container.GetRequiredService<IExperimentRunner>().RunAsync(plan, default);
        var context = Study.ContextLabels(corpus);
        Assert.Equal(context.Concat(translations), provider.Inputs);
        var space = new VectorSpace(OpenAiOptions.SMALL, 256);
        Assert.Equal(space, provider.Last);
        var extra = await store.ReadAsync(space, context, new TranslationCount(translations.Length), default);
        Assert.Equal(provider.Inputs.Length, extra.Vectors.Length);
        Assert.Equal(3, extra.InputTokens);
        Assert.Equal(["additional.json", "translations.json"], _folder.GetFiles().Select(file => file.Name).Order());
        var json = await File.ReadAllTextAsync(Path.Join(_folder.FullName, "additional.json"));
        Assert.DoesNotContain("Private label", json);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InvalidTranslationsStopLiveStudyBeforeAnyProviderCallAsync(bool missing)
    {
        var plan = ExperimentArguments.Parse(["--live", "--study", "--refresh-extra"]);
        await using var container = Build(plan, out var provider);
        var store = container.GetRequiredService<ISportsStore>();
        var corpus = await store.LoadCorpusAsync(default);
        var translations = corpus.Teams.Select(team => team.Text).ToArray();
        translations[^1] = " ";
        var json = JsonSerializer.Serialize(missing ? translations[..^1] : translations);
        await File.WriteAllTextAsync(Translations, json);
        var runner = container.GetRequiredService<IExperimentRunner>();
        await Assert.ThrowsAsync<InvalidDataException>(() => runner.RunAsync(plan, default));
        Assert.Null(provider.Last);
        Assert.Equal("translations.json", Assert.Single(_folder.GetFiles()).Name);
    }

    [Fact]
    public async Task CanceledLiveStudySkipsTranslationFileAndProviderAsync()
    {
        var plan = ExperimentArguments.Parse(["--live", "--study", "--refresh-extra"]);
        await using var container = Build(plan, out var provider);
        var runner = container.GetRequiredService<IExperimentRunner>();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            runner.RunAsync(plan, new CancellationToken(true)));
        Assert.Null(provider.Last);
        Assert.Empty(_folder.GetFiles());
    }

    public void Dispose() => _folder.Delete(recursive: true);

    private ServiceProvider Build(ExperimentPlan plan, out StubProvider recorder)
    {
        var services = new ServiceCollection();
        global::Playground.Sports.Hosting.Composition.Register(services, plan, "offline-test-key");
        services.RemoveAll<ISportsStore>();
        services.AddSingleton(_ => SportsStoreFactory.Create(AppContext.BaseDirectory, _folder.FullName));
        services.RemoveAll<IEmbeddingProvider>();
        services.AddSingleton(ProviderFactory.Create(out recorder));
        return services.BuildServiceProvider();
    }

    private string Translations => Path.Join(_folder.FullName, "translations.json");

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();
}
