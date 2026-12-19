using BenchmarkDotNet.Running;

using Benchmarks;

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
