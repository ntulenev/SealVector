using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Sports;
using Sports.Hosting;

var plan = ExperimentPlan.Parse(args);
using var host = Composition.Build(plan);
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
