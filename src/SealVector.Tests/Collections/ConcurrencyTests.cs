using System.Globalization;

using SealVector.Abstractions.Snapshots;
using SealVector.Models.Collections;
using SealVector.Models.Search;
using SealVector.Persistence.Snapshots;

namespace SealVector.Tests.Collections;

[Trait("Category", "Integration")]
public sealed class ConcurrencyTests
{
    [Theory]
    [InlineData(IndexType.Flat)]
    [InlineData(IndexType.Ivf)]
    [InlineData(IndexType.Hnsw)]
    public async Task ReadersOnlySeeCompleteRostersDuringBatchReplacementAsync(IndexType strategy)
    {
        var index = new VectorIndex(new(new("football", 2), DistanceMetric.Euclidean, strategy, Clusters: 2));
        index.UpsertBatch(Roster(0));
        index.Rebuild();
        var original = index.Snapshot();
        await RaceAsync(worker =>
        {
            for (var generation = 1; generation <= 100; generation++)
            {
                if (worker == 0)
                {
                    index.UpsertBatch(Roster(generation));
                    continue;
                }
                var hits = index.SearchVector([0, 0], ROSTER_SIZE, efSearch: ROSTER_SIZE);
                Assert.Equal(ROSTER_SIZE, hits.Select(hit => hit.Id).Distinct().Count());
                var version = Assert.Single(hits.Select(hit => hit.Text).Distinct());
                Assert.All(hits, hit => Assert.Equal(double.Parse(version, CultureInfo.InvariantCulture), hit.Score));
            }
        });
        Assert.All(original, player => Assert.Equal("0", player.Text));
        Assert.All(index.Snapshot(), player => Assert.Equal("100", player.Text));
    }

    [Fact]
    public async Task ConcurrentReadersNeverCombineDifferentSnapshotGenerationsAsync()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            ISnapshotStore store = new FileSnapshotStore(directory.FullName);
            var name = new CollectionName("players");
            var index = new VectorIndex(new(new("football", 2), DistanceMetric.Euclidean));
            index.UpsertBatch(Roster(0));
            store.Save(name, index);
            await RaceAsync(worker =>
            {
                ISnapshotStore reader = new FileSnapshotStore(directory.FullName);
                for (var generation = 1; generation <= 24; generation++)
                {
                    if (worker == 0)
                    {
                        index.UpsertBatch(Roster(generation));
                        store.Save(name, index);
                        continue;
                    }
                    var rows = reader.Load(name).Snapshot();
                    Assert.Equal(ROSTER_SIZE, rows.Length);
                    var version = Assert.Single(rows.Select(row => row.Text).Distinct());
                    Assert.All(rows, row => Assert.Equal(float.Parse(version, CultureInfo.InvariantCulture),
                        row.Vector[0]));
                }
            });
            Assert.All(store.Load(name).Snapshot(), row => Assert.Equal("24", row.Text));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    private static VectorRecord[] Roster(int generation) => Enumerable.Range(1, ROSTER_SIZE)
        .Select(id => new VectorRecord($"player-{id}", generation.ToString(CultureInfo.InvariantCulture),
            [generation, 0])).ToArray();

    private static async Task RaceAsync(Action<int> work)
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable.Range(0, 5).Select(async worker =>
        {
            await start.Task;
            work(worker);
        }).ToArray();
        start.SetResult();
        await Task.WhenAll(tasks).WaitAsync(_deadline);
    }

    private const int ROSTER_SIZE = 8;
    private static readonly TimeSpan _deadline = TimeSpan.FromSeconds(60);
}
