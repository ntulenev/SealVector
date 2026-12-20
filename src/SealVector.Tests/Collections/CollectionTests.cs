using Microsoft.Extensions.DependencyInjection;

using SealVector.Abstractions.Collections;
using SealVector.Collections;
using SealVector.Models.Collections;
using SealVector.Tests.Hosting;

namespace SealVector.Tests.Collections;

[Trait("Category", "Unit")]
public sealed class CollectionTests
{
    [Fact]
    public void UpdatesAreIsolatedAndFilterBeforeRanking()
    {
        using var host = TestHost.Build();
        var db = host.Services.GetRequiredService<IVectorDatabase>();
        var teams = db.Create("teams", new(new("local", 2)));
        var women = new Dictionary<string, string> { ["gender"] = "Women" };
        float[] vector = [0, 1];
        teams.UpsertVector(new("a", "United", [1, 0]));
        teams.UpsertVector(new("b", "United Women", vector, women));
        var before = teams.Snapshot();
        vector[0] = 4;
        women.Clear();
        var hit = Assert.Single(teams.SearchVector([1, 0], 1, new Dictionary<string, string> { ["gender"] = "Women" }));
        Assert.Equal("b", hit.Id);
        Assert.Equal(0, hit.Score);
        teams.UpsertVector(new("b", "City", [1, 0]));
        Assert.Equal("United Women", before[1].Text);
        Assert.Equal("City", db.Open("teams").Get("b")!.Text);
        Assert.Throws<ArgumentException>(() => teams.UpsertBatch([new("c", "Cup", [1, 1]), new("d", "Bad", [1])]));
        Assert.Equal(2, teams.Count);
        Assert.True(teams.Delete("a"));
        Assert.False(teams.Delete("a"));
        Assert.Equal("b", Assert.Single(teams.SearchVector([1, 0], 3)).Id);
        Assert.Throws<InvalidOperationException>(() => db.Create("teams", teams.Spec));
        Assert.Throws<ArgumentException>(() => db.Create("../teams", teams.Spec));
        Assert.True(db.Drop("teams"));
        Assert.Empty(db.Names());
        var catalog = host.Services.GetRequiredService<IVectorCatalog>();
        var title = new CollectionName("league");
        catalog.Create(title, teams.Spec);
        Assert.True(catalog.Drop(title));
        Assert.False(catalog.Drop(title));
    }
}
