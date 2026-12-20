using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Playground.Abstractions.Experiments;
using Playground.Models.Experiments;
using Playground.Sports.Hosting;

namespace Playground.Sports;

/// <summary>
/// Runs a single command and shuts down the sports host on completion or cancellation.
/// </summary>
internal static class Program
{
    /// <summary>
    /// Parses the requested sports experiments and runs them in a dedicated host.
    /// </summary>
    /// <param name="args">
    /// Command-line arguments supplied to the sports runner.
    /// </param>
    internal static async Task Main(string[] args)
    {
        var plan = ExperimentArguments.Parse(args);
        using var host = Composition.Build(plan);
        await RunAsync(host, plan);
    }

    /// <summary>
    /// Executes the experiment plan using services from the configured host.
    /// </summary>
    /// <param name="host">
    /// Configured sports host owning the experiment services.
    /// </param>
    /// <param name="plan">
    /// Experiments and provider modes selected at startup.
    /// </param>
    internal static async Task RunAsync(IHost host, ExperimentPlan plan)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(plan);
        await host.StartAsync();
        var token = host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
        try
        {
            var runner = host.Services.GetRequiredService<IExperimentRunner>();
            await runner.RunAsync(plan, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            Console.Error.WriteLine("Experiment canceled.");
        }
        finally
        {
            await host.StopAsync();
        }
    }
}
