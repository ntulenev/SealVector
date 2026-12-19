namespace Sports.Tests;

internal sealed class CanceledRunner : IExperimentRunner
{
    public Task RunAsync(ExperimentPlan plan, CancellationToken token) =>
        throw new OperationCanceledException(token);
}
