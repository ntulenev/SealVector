using System.Buffers;
using System.IO.MemoryMappedFiles;

using BenchmarkDotNet.Attributes;

using SealVector.Models.Search;

namespace SealVector.Benchmarks;

/// <summary>
/// Compares full cosine scans of the same deterministic input using a checksum.
/// </summary>
[MemoryDiagnoser]
public class ScanBenchmarks
{
    /// <summary>
    /// Generates the corpus once outside the timed interval.
    /// </summary>
    [GlobalSetup]
    public void Setup()
    {
        const int SEED = 42;
        var random = new Random(SEED);
        _data = Enumerable.Range(0, COUNT * WIDTH).Select(_ => random.NextSingle() - OFFSET).ToArray();
        _rows = _data.Chunk(WIDTH).ToArray();
        _query = _rows[0];
        var bytes = (long)_data.Length * sizeof(float);
        if (Anonymous)
        {
            _mapping = MemoryMappedFile.CreateNew(null, bytes);
        }
        else
        {
            _file = Path.GetTempFileName();
            _mapping = MemoryMappedFile.CreateFromFile(_file, FileMode.Open, null, bytes);
        }
        _view = _mapping.CreateViewAccessor();
        _view.WriteArray(0, _data, 0, _data.Length);
        _view.Flush();
    }

    /// <summary>
    /// Releases the mapped temporary file.
    /// </summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        _view.Dispose();
        _mapping.Dispose();
        if (!Anonymous)
        {
            File.Delete(_file);
        }
    }

    /// <summary>
    /// Scores individual row arrays using the scalar reference.
    /// </summary>
    [Benchmark(Baseline = true)]
    public double Scalar()
    {
        double sum = 0;
        foreach (var row in _rows)
        {
            sum += VectorMath.Measure(row, _query, DistanceMetric.Cosine);
        }
        return sum;
    }

    /// <summary>
    /// Scans contiguous scalar spans.
    /// </summary>
    [Benchmark]
    public double Contiguous() => Scan(_data, false);

    /// <summary>
    /// Scans contiguous spans with SIMD.
    /// </summary>
    [Benchmark]
    public double Simd() => Scan(_data, true);

    /// <summary>
    /// Reads the mapped file into a rented array before scanning.
    /// </summary>
    [Benchmark]
    public double Mapped()
    {
        var buffer = ArrayPool<float>.Shared.Rent(_data.Length);
        try
        {
            _view.ReadArray(0, buffer, 0, _data.Length);
            return Scan(buffer, true);
        }
        finally
        {
            ArrayPool<float>.Shared.Return(buffer);
        }
    }

    /// <summary>
    /// Distributes disjoint output slots across workers.
    /// </summary>
    [Benchmark]
    public double ParallelSimd()
    {
        var scores = ArrayPool<double>.Shared.Rent(COUNT);
        try
        {
            Parallel.For(0, COUNT, i => scores[i] = SimdMath.Measure(_rows[i], _query, DistanceMetric.Cosine));
            double sum = 0;
            for (var i = 0; i < COUNT; i++)
            {
                sum += scores[i];
            }
            return sum;
        }
        finally
        {
            ArrayPool<double>.Shared.Return(scores);
        }
    }

    private double Scan(float[] data, bool simd)
    {
        double sum = 0;
        for (var i = 0; i < COUNT; i++)
        {
            var row = data.AsSpan(i * WIDTH, WIDTH);
            sum += simd ? SimdMath.Measure(row, _query, DistanceMetric.Cosine)
                : VectorMath.Measure(row, _query, DistanceMetric.Cosine);
        }
        return sum;
    }

    /// <summary>
    /// Selects an anonymous mapping for scans that do not require a disk-backed file.
    /// </summary>
    internal bool Anonymous { get; init; }

    private const int COUNT = 4096;
    private const int WIDTH = 256;
    private const float OFFSET = 0.5f;
    private float[] _data = [];
    private float[][] _rows = [];
    private float[] _query = [];
    private string _file = string.Empty;
    private MemoryMappedFile _mapping = null!;
    private MemoryMappedViewAccessor _view = null!;
}
