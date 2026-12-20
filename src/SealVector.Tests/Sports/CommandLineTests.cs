using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Playground.Sports.Experiments;

namespace SealVector.Tests.Sports;

[Collection(nameof(CommandLineCollection))]
[Trait("Category", "Integration")]
public sealed class CommandLineTests
{
    [Fact]
    public async Task OfflineStudyRanksTheBundledTeamsWithoutPopulatingACacheAsync()
    {
        var directory = Directory.CreateTempSubdirectory();
        var originalDirectory = Directory.GetCurrentDirectory();
        var originalOutput = Console.Out;
        using var output = new StringWriter();
        try
        {
            Directory.SetCurrentDirectory(directory.FullName);
            Console.SetOut(output);
            await global::Playground.Sports.Program.Main(["--study"]);
            Assert.Empty(directory.GetFileSystemInfos());
        }
        finally
        {
            Console.SetOut(originalOutput);
            Directory.SetCurrentDirectory(originalDirectory);
            directory.Delete(true);
        }
        var report = output.ToString();
        Assert.Contains("live=False", report);
        Assert.Contains("With context: Top-1 14/14, Top-5 14/14", report);
        Assert.Contains("English to translated:", report);
        Assert.Contains("Translated to English:", report);
    }

    [Fact]
    public async Task ShutdownAtStartupCancelsTheExperimentAndStopsTheHostAsync()
    {
        var plan = ExperimentPlan.Parse([]);
        using var host = global::Playground.Sports.Hosting.Composition.Build(plan);
        var lifetime = host.Services.GetRequiredService<IHostApplicationLifetime>();
        using var registration = lifetime.ApplicationStarted.Register(lifetime.StopApplication);
        var original = Console.Error;
        using var error = new StringWriter();
        try
        {
            Console.SetError(error);
            await global::Playground.Sports.Program.RunAsync(host, plan);
        }
        finally
        {
            Console.SetError(original);
        }
        Assert.True(lifetime.ApplicationStopped.IsCancellationRequested);
        Assert.Contains("Experiment canceled.", error.ToString());
    }
}
