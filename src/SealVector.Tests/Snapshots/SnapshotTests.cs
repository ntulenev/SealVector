using SealVector.Collections;
using SealVector.Models.Search;
using SealVector.Storage;

namespace SealVector.Tests.Snapshots;

[Trait("Category", "Integration")]
public sealed class SnapshotTests
{
    [Theory]
    [InlineData(IndexType.Ivf)]
    [InlineData(IndexType.Hnsw)]
    public void ApproximateIndexesRestoreAndRecoverFromTruncatedCache(IndexType type)
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var teams = new VectorCollection(new(new("test", 2), DistanceMetric.Euclidean, type));
            for (var i = 0; i < 50; i++)
            {
                teams.UpsertVector(new($"club{i}", "Club", [i, 1]));
            }
            teams.Rebuild();
            var expected = teams.SearchVector([13, 1], 5).Select(x => x.Id).ToArray();
            SnapshotStore.Save(root.FullName, "clubs", teams);
            var saved = root.GetFiles("index.bin", SearchOption.AllDirectories).Single();
            for (var pass = 0; pass < 2; pass++)
            {
                var restored = SnapshotStore.Load(root.FullName, "clubs");
                Assert.Equal(expected, restored.SearchVector([13, 1], 5).Select(x => x.Id));
                restored.UpsertVector(new("new", "Chelsea", [12.5f, 1]));
                Assert.Equal("new", restored.SearchVector([12.5f, 1], 1).Single().Id);
                using var output = saved.OpenWrite();
                output.SetLength(19);
            }
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void ReopensLatestGenerationOfflineAndDetectsTruncation()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var teams = new VectorCollection(new(new("sports", 2)));
            teams.UpsertVector(new("a", "United", [1, 0]));
            teams.UpsertVector(new("b", "City", [0, 1]));
            SnapshotStore.Save(root.FullName, "teams", teams);
            teams.Delete("b");
            teams.UpsertVector(new("a", "Leeds", [1, 1], new Dictionary<string, string> { ["country"] = "England" }));
            teams.UpsertVector(new("c", "Arsenal", [1, -1]));
            SnapshotStore.Save(root.FullName, "teams", teams);
            var restored = SnapshotStore.Load(root.FullName, "teams");
            Assert.Equal(teams.Spec, restored.Spec);
            Assert.Equal("England", restored.Get("a")!.Metadata["country"]);
            Assert.Null(restored.Get("b"));
            Assert.Equal(teams.SearchVector([1, 1], 5).Select(x => (x.Id, x.Text, x.Score)),
                restored.SearchVector([1, 1], 5).Select(x => (x.Id, x.Text, x.Score)));
            foreach (var file in root.GetFiles("vectors.bin", SearchOption.AllDirectories))
            {
                using var stream = file.OpenWrite();
                stream.SetLength(stream.Length - 1);
            }
            Assert.Throws<InvalidDataException>(() => SnapshotStore.Load(root.FullName, "teams"));
        }
        finally
        {
            root.Delete(true);
        }
    }
}
