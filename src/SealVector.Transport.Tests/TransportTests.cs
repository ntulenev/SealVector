using System.Text.Json;

using SealVector.Models.Collections;
using SealVector.Models.Search;
using SealVector.Transport.Wire;

namespace SealVector.Transport.Tests;

[Trait("Category", "Unit")]
public sealed class TransportTests
{
    [Fact]
    public void NonDefaultIndexSettingsSurviveSerialization()
    {
        var spec = new CollectionSpec(new("football", 4), DistanceMetric.DotProduct, IndexType.Hnsw,
            11, 3, 5, 37, 19);
        var record = new CollectionResponse("teams", CollectionMapping.ToWire(spec), 23);
        var saved = RoundTrip(record);
        Assert.Equal(record, saved);
        Assert.Equal(spec, CollectionMapping.ToSpec(saved.Spec));
        Assert.Equal(new EmbeddingInfo(true, false), RoundTrip(new EmbeddingInfo(true, false)));
    }

    [Fact]
    public void OptionalEvidenceAndTimingsArePreservedWithoutAddingEmptyFields()
    {
        var hit = new HitResponse("mun", "United", new Dictionary<string, string>(), 1, new(1, 0.5, 0.8));
        var result = new RankingResponse([hit], 3, 2, 17, new([1, 0], 1, 1), true);
        var saved = RoundTrip(result);
        Assert.Equal(hit.Hybrid, Assert.Single(saved.Hits).Hybrid);
        Assert.Equal([1f, 0f], saved.Explanation!.Query);
        Assert.True(saved.CacheHit);
        var plain = result with { Hits = [hit with { Hybrid = null }], Explanation = null, CacheHit = false };
        var json = JsonSerializer.Serialize(plain, JsonSerializerOptions.Web);
        Assert.DoesNotContain("hybrid", json);
        Assert.DoesNotContain("explanation", json);
        Assert.DoesNotContain("cacheHit", json);
    }

    private static T RoundTrip<T>(T value) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value))!;
}
