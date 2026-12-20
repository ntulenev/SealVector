using System.Text.Json;

using SealVector.Models.Collections;
using SealVector.Persistence.Snapshots;

namespace SealVector.Persistence.Tests;

[Trait("Category", "Unit")]
public sealed class SnapshotMetadataTests
{
    [Fact]
    public void ManifestMustIdentifyOneSupportedGeneration()
    {
        var valid = new SnapshotHeader(1, new(new("clubs", 2)), 1, Guid.NewGuid());
        Assert.Equal(valid, Read(valid));
        Assert.Throws<InvalidDataException>(() => Read(null));
        Assert.Throws<InvalidDataException>(() => Read(valid with { Count = -1 }));
        Assert.Throws<InvalidDataException>(() => Read(valid with { Version = 2 }));
        Assert.Throws<InvalidDataException>(() => Read(valid with { Spec = null! }));
        Assert.Throws<InvalidDataException>(() => Read(valid with { Spec = valid.Spec with { Space = null! } }));
        Assert.Throws<InvalidDataException>(() => Read(valid with { Generation = Guid.Empty }));

        static SnapshotHeader Read(SnapshotHeader? header)
        {
            return SnapshotHeader.Read(JsonSerializer.Serialize(header), 1, JsonSerializerOptions.Default);
        }
    }

    [Fact]
    public void LabelStreamMustBeAlignedCompleteAndUnique()
    {
        var index = new VectorIndex(new(new("clubs", 2)));
        index.UpsertVector(new("mun", "United", [1, 0]));
        var label = new StoredLabel(1, "lee", "Leeds", new Dictionary<string, string>());
        Assert.Equal("lee", Read(label).Id);
        Assert.Throws<EndOfStreamException>(() =>
            StoredLabel.Read(TextReader.Null, index, JsonSerializerOptions.Default));
        Assert.Throws<InvalidDataException>(() => Read(null));
        Assert.Throws<InvalidDataException>(() => Read(label with { Position = 0 }));
        Assert.Throws<InvalidDataException>(() => Read(label with { Id = "mun" }));
        Assert.Throws<InvalidDataException>(() => Read(label with { Id = " " }));
        Assert.Throws<InvalidDataException>(() => Read(label with { Metadata = null! }));

        StoredLabel Read(StoredLabel? item)
        {
            using var input = new StringReader(JsonSerializer.Serialize(item));
            return StoredLabel.Read(input, index, JsonSerializerOptions.Default);
        }
    }
}
