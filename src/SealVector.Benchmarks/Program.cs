using BenchmarkDotNet.Running;

namespace SealVector.Benchmarks;

/// <summary>
/// Routes command line options to repeatable player studies or BenchmarkDotNet.
/// </summary>
internal static class Program
{
    /// <summary>
    /// Selects a workload using the command line arguments.
    /// </summary>
    /// <param name="args">
    /// Study selection or BenchmarkDotNet flags.
    /// </param>
    internal static async Task Main(string[] args)
    {
        if (args is ["--graph", var dataset])
        {
            GraphStudy.Run(dataset);
            return;
        }

        if (args is ["--mixed"])
        {
            await MixedStudy.RunAsync();
            return;
        }

        if (args is ["--scale", var profile])
        {
            PlayerStudy.Run(profile);
            return;
        }
        BenchmarkSwitcher.FromAssembly(typeof(ScanBenchmarks).Assembly).Run(args);
    }
}
