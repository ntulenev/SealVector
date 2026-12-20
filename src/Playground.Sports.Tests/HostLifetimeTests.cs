using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Playground.Abstractions.Experiments;

namespace Playground.Sports.Tests;

[Trait("Category", "Unit")]
public sealed class HostLifetimeTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShutdownIsAlwaysCompletedAndExternalCancellationIsPropagatedAsync(bool shutdown)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSingleton<IExperimentRunner, CanceledRunner>();
        using var host = builder.Build();
        var lifetime = host.Services.GetRequiredService<IHostApplicationLifetime>();
        using var callback = lifetime.ApplicationStarted.Register(() =>
        {
            if (shutdown)
            {
                lifetime.StopApplication();
            }
        });
        var plan = ExperimentArguments.Parse([]);
        if (shutdown)
        {
            await Program.RunAsync(host, plan);
        }
        else
        {
            await Assert.ThrowsAsync<OperationCanceledException>(() => Program.RunAsync(host, plan));
        }
        Assert.True(lifetime.ApplicationStopped.IsCancellationRequested);
    }
}
