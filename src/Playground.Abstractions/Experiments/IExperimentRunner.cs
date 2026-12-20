using Playground.Models.Experiments;

namespace Playground.Abstractions.Experiments;

/// <summary>
/// Runs a configured sports study with host-selected provider capabilities.
/// </summary>
internal interface IExperimentRunner
{
    /// <summary>
    /// Runs one plan and reports rankings and usage.
    /// </summary>
    /// <param name="plan">
    /// Selected CLI operations.
    /// </param>
    /// <param name="token">
    /// Cancels file and network operations.
    /// </param>
    Task RunAsync(ExperimentPlan plan, CancellationToken token);
}
