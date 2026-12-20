using System.Text;
using System.Text.Json;

using Microsoft.Extensions.DependencyInjection;

using Playground.Abstractions.Fixtures;
using Playground.Infrastructure.Fixtures;
using Playground.Infrastructure.Storage;
using Playground.Logic.Seeding;

using SealVector.Abstractions.Collections;
using SealVector.Collections;

namespace SealVector.Tests.Playground;

[Trait("Category", "Unit")]
public sealed class FixtureTests
{
    [Fact]
    public void MissingCaptureLeavesTheCatalogEmpty()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ICapturedEmbeddings, EmptyCaptures>();
        services.AddSingleton<ISeedSource, SeedSource>();
        services.AddSingleton<ICatalogSeed, SportsSeed>();
        services.AddSingleton<IVectorCatalog, VectorDatabase>();
        using var container = services.BuildServiceProvider();
        var catalog = container.GetRequiredService<IVectorCatalog>();
        var seed = container.GetRequiredService<ICatalogSeed>();
        Assert.Throws<InvalidDataException>(() => seed.Populate(catalog));
        Assert.Empty(catalog.List());
    }

    [Fact]
    public void SeedReadsCanonicalRowsWithoutRequiringExperimentLabelsOrSquadMetadata()
    {
        const string JSON = """
            {"teams":[{"id":"mun","text":"Manchester United"}],"championships":[],"players":[]}
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(JSON));
        var team = Assert.Single(SportsData.Read(stream).Teams);
        Assert.Equal("mun", team.Id);
        Assert.Equal("Manchester United", team.Text);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"teams":[]}""")]
    [InlineData("""{"teams":[],"championships":[]}""")]
    [InlineData("""{"teams":[null],"championships":[],"players":[]}""")]
    [InlineData("""{"teams":[],"championships":[{"text":"FA Cup"}],"players":[]}""")]
    [InlineData("""{"teams":[],"championships":[],"players":[{"id":"player-1","text":" "}]}""")]
    public void SeedRequiresAllSectionsAndIdentifiableDocuments(string json)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        Assert.Throws<InvalidDataException>(() => SportsData.Read(stream));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"space":{"model":"football","dimensions":2}}""")]
    [InlineData("""{"space":{"model":"football","dimensions":2},"batch":{}}""")]
    public void IncompleteCapturesAreRejectedAsInvalidData(string json)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        Assert.Throws<InvalidDataException>(() => Captured.Read(stream));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("Leeds|LEEDS")]
    public void LabelKeysMustBeUnambiguousForCaseInsensitiveSearch(string names)
    {
        string[] labels = names.Length == 0 ? [] : names.Split('|');
        var vectors = labels.Select(_ => new float[] { 1, 0 }).ToArray();
        var data = new Captured(new("football", 2), labels, new(vectors, 2));
        using var stream = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(data, JsonSerializerOptions.Web));
        Assert.Throws<InvalidDataException>(() => Captured.Read(stream));
    }
}
