using BenchmarkDotNet.Running;

using Benchmarks;

BenchmarkSwitcher.FromAssembly(typeof(ScanBenchmarks).Assembly).Run(args);
