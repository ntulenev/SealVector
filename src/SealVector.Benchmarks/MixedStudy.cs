using System.Diagnostics;
using System.Globalization;

using SealVector.Models.Collections;
using SealVector.Models.Search;

namespace SealVector.Benchmarks;

/// <summary>
/// Measures aggregate throughput with synchronized player searches and replacements.
/// </summary>
internal static class MixedStudy
{
    /// <summary>
    /// Measures concurrent searches and mutations against a shared collection.
    /// </summary>
    internal static async Task RunAsync()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var random = new Random(SEED);
        var players = Enumerable.Range(0, COUNT).Select(i => new VectorRecord($"player-{i}", $"Player {i}",
            Enumerable.Range(0, WIDTH).Select(_ => random.NextSingle() - OFFSET).ToArray())).ToArray();
        Console.WriteLine("variant,readers,reads,writes,elapsedMs,operationsPerSecond");
        foreach (var type in Enum.GetValues<IndexType>())
        {
            var index = new VectorIndex(new(new("players", WIDTH), Index: type));
            index.UpsertBatch(players);
            index.Rebuild();
            using var barrier = new Barrier(READERS + 1);
            using var start = new ManualResetEventSlim();
            var tasks = Enumerable.Range(0, READERS + 1).Select(worker => Task.Factory.StartNew(() =>
            {
                start.Wait();
                for (var round = 0; round < ROUNDS; round++)
                {
                    if (!barrier.SignalAndWait(_timeout))
                    {
                        throw new TimeoutException("Player workers failed to synchronize.");
                    }
                    if (worker == READERS)
                    {
                        index.UpsertVector(players[round]);
                        continue;
                    }
                    for (var i = 0; i < READS_PER_ROUND; i++)
                    {
                        var query = players[round + i + worker].Vector;
                        _ = index.SearchVector(query.AsSpan(), K);
                    }
                }
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();
            var timer = Stopwatch.StartNew();
            start.Set();
            await Task.WhenAll(tasks);
            timer.Stop();
            const int READS = READERS * READS_PER_ROUND * ROUNDS;
            var throughput = (READS + ROUNDS) / timer.Elapsed.TotalSeconds;
            var elapsed = timer.Elapsed.TotalMilliseconds;
            Console.WriteLine($"{type},{READERS},{READS},{ROUNDS},{elapsed:F2},{throughput:F2}");
        }
    }

    private const int READERS = 4;
    private const int READS_PER_ROUND = 5;
    private const int ROUNDS = 20;
    private const int K = 5;
    private const int COUNT = 1000;
    private const int WIDTH = 256;
    private const int SEED = 101;
    private const float OFFSET = 0.5f;
    private static readonly TimeSpan _timeout = TimeSpan.FromMinutes(1);
}
