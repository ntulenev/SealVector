using Microsoft.Extensions.DependencyInjection;

using SealVector.Client;

namespace SealVector.Tests;

[Trait("Category", "Architecture")]
public sealed class ContractTests
{
    [Fact]
    public void OriginalSdkTypesForwardToSharedTransport()
    {
        var sdk = typeof(VectorClient).Assembly;
        foreach (var contract in new[] { typeof(Document), typeof(SearchRequest),
            typeof(SearchResponse), typeof(CollectionInfo) })
        {
            Assert.Equal("SealVector.Transport", contract.Assembly.GetName().Name);
            Assert.Contains(contract, sdk.GetForwardedTypes());
        }
    }

    [Fact]
    public void CollectionKeysAreValidatedAndRecordKeysKeepOrdinalIdentity()
    {
        Assert.Throws<ArgumentException>(() => new CollectionName("../teams"));
        Assert.Throws<ArgumentException>(() => new CollectionName("Teams"));
        Assert.Throws<ArgumentException>(() => new RecordId(" "));
        using var host = TestHost.Build();
        var teams = host.Services.GetRequiredService<IVectorDatabase>().Create("clubs-1", new(new("demo", 2)));
        teams.UpsertBatch([new("mun", "United", [1, 0]), new("MUN", "City", [0, 1])]);
        Assert.Equal(2, teams.Count);
        Assert.Equal("City", teams.Get("MUN")!.Text);
    }
}
