using Playground.Abstractions.Experiments;
using Playground.Models.Experiments;

namespace Playground.Sports.Tests;

internal sealed class CanceledRunner : IExperimentRunner
{
    public Task RunAsync(ExperimentPlan plan, CancellationToken token) =>
        throw new OperationCanceledException(token);
}
