using Microsoft.Extensions.DependencyInjection;

using SealVector.Client;
using SealVector.Collections;
using SealVector.Models.Collections;
using SealVector.Tests.Hosting;
using SealVector.Transport.Results;
using SealVector.Transport.Wire;

namespace SealVector.Tests.Architecture;

[Trait("Category", "Architecture")]
public sealed class ContractTests
{
    [Fact]
    public void SdkUsesSharedTransportContracts()
    {
        var sdk = typeof(VectorClient).Assembly.GetReferencedAssemblies();
        Assert.Contains(sdk, reference => reference.Name == "SealVector.Transport");
        foreach (var contract in new[] { typeof(Document), typeof(SearchRequest),
            typeof(SearchResponse), typeof(CollectionInfo) })
        {
            Assert.Equal("SealVector.Transport", contract.Assembly.GetName().Name);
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
