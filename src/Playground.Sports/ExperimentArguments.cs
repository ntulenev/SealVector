using Playground.Models.Experiments;

namespace Playground.Sports;

/// <summary>
/// Converts the sports host's command-line switches into an experiment plan.
/// </summary>
internal static class ExperimentArguments
{
    /// <summary>
    /// Translates command-line switches into a sports experiment plan.
    /// </summary>
    /// <param name="args">
    /// Command-line arguments supplied to the sports runner.
    /// </param>
    internal static ExperimentPlan Parse(IReadOnlyCollection<string> args) =>
        new(args.Contains(LIVE), args.Contains(COMPARE), args.Contains(STUDY), args.Contains(REVIEW),
            args.Contains(REFRESH))
        { Hybrid = args.Contains(HYBRID) };

    private const string HYBRID = "--hybrid";
    private const string LIVE = "--live";
    private const string COMPARE = "--compare";
    private const string STUDY = "--study";
    private const string REVIEW = "--review";
    private const string REFRESH = "--refresh-extra";
}
