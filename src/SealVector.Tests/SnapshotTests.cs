namespace SealVector.Tests;

public sealed class SnapshotTests
{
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
