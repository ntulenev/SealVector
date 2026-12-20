using System.Globalization;

namespace SealVector.Benchmarks.Tests;

public sealed class BenchmarkTests
{
    [Fact]
    [Trait("Category", "Unit")]
    public void ScanLayoutsPreserveTheReferenceSum()
    {
        var scan = new ScanBenchmarks { Anonymous = true };
        scan.Setup();
        try
        {
            var scalar = scan.Scalar();
            Assert.Equal(scalar, scan.Contiguous(), 8);
            Assert.Equal(scalar, scan.Simd(), 8);
            Assert.Equal(scalar, scan.Mapped(), 8);
            Assert.Equal(scalar, scan.ParallelSimd(), 8);
        }
        finally
        {
            scan.Cleanup();
        }
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void ProfilesDeclareRealisticSizesBeforeAllocation()
    {
        Assert.Equal((1000, 256), PlayerStudy.Size("small"));
        Assert.Equal((10000, 512), PlayerStudy.Size("medium"));
        Assert.Equal((100000, 1536), PlayerStudy.Size("large"));
        Assert.Equal((1000000, 256), PlayerStudy.Size("stress"));
        Assert.Equal(new GraphWorkload("medium", 10000, 512, true), GraphStudy.Workload("medium"));
        Assert.Equal(new GraphWorkload("stress", 1000000, 256, false), GraphStudy.Workload("stress"));
        Assert.Throws<ArgumentException>(() => GraphStudy.Workload("unknown"));
        Assert.Throws<ArgumentException>(() => PlayerStudy.Size("unknown"));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task GraphReplayExportsReferenceRowsAndStressModeSkipsExportAsync()
    {
        var lines = await CaptureAsync(async () =>
        {
            await Assert.ThrowsAsync<ArgumentException>(() => Program.Main(["--graph", "unknown"]));
            using var output = new MemoryStream();
            GraphStudy.Run(GraphStudy.Workload("sports"), output);
            output.Position = 0;
            using var reader = new BinaryReader(output);
            Assert.Equal(24, reader.ReadInt32());
            Assert.True(reader.ReadInt32() > 0);
            Assert.Equal(256, reader.ReadInt32());
            using var skipped = new MemoryStream();
            GraphStudy.Run(new GraphWorkload("league", 32, 8, false), skipped);
            Assert.Equal(0, skipped.Length);
        });
        Assert.Equal(12, lines.Count(line => line.StartsWith("sports,")));
        Assert.Equal(4, lines.Count(line => line.StartsWith("league,")));
        foreach (var row in lines.Where(line => !line.StartsWith("dataset,")))
        {
            Assert.InRange(double.Parse(row.Split(',')[5], CultureInfo.InvariantCulture), 0, 1);
        }
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task ScaleUsesExactReferenceAndMixedRunsEveryIndexAsync()
    {
        var results = await CaptureAsync(() => Program.Main(["--scale", "small"]));
        Assert.Contains("1000,256,Flat,1.0000", results[1]);
        Assert.Contains(results, line => line.Contains("Hnsw"));
        Assert.Contains(results, line => line.Contains("Int8"));
        var mixed = await CaptureAsync(() => Program.Main(["--mixed"]));
        Assert.Equal(4, mixed.Length);
        Assert.All(mixed.Skip(1), line => Assert.Contains(",4,400,20,", line));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ExportsReferenceFileAndScansDiskMappingAsync()
    {
        var folder = Directory.GetCurrentDirectory();
        var temporary = Directory.CreateTempSubdirectory();
        try
        {
            Directory.SetCurrentDirectory(temporary.FullName);
            await CaptureAsync(() => Program.Main(["--graph", "sports"]));
            using var reader = new BinaryReader(File.OpenRead("artifacts/sports.bin"));
            Assert.Equal(24, reader.ReadInt32());
            var scan = new ScanBenchmarks();
            scan.Setup();
            try
            {
                Assert.Equal(scan.Scalar(), scan.Mapped(), 8);
            }
            finally
            {
                scan.Cleanup();
            }
        }
        finally
        {
            Directory.SetCurrentDirectory(folder);
            temporary.Delete(true);
        }
    }

    private static async Task<string[]> CaptureAsync(Func<Task> run)
    {
        var original = Console.Out;
        var culture = CultureInfo.CurrentCulture;
        using var output = new StringWriter();
        try
        {
            Console.SetOut(output);
            await run();
            return output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        }
        finally
        {
            Console.SetOut(original);
            CultureInfo.CurrentCulture = culture;
        }
    }
}
