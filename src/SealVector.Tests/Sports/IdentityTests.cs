using System.Collections.Immutable;

using Sports;

namespace SealVector.Tests;

public sealed class IdentityTests
{
    [Theory]
    [InlineData("Man City", "mci", "Manchester City")]
    [InlineData("Manchester Utd FC", "mun", "Manchester United")]
    [InlineData("Leeds Utd", "lee", "Leeds United")]
    public void RegisteredAliasesRequireTheirSpecificTarget(string label, string id, string club)
    {
        var squad = new Squad("Football", "England", "Men", "Senior");
        var source = new TeamLabel(label, squad);
        var target = new Hit(id, club, squad.Attributes(), 1);
        Assert.Equal(new TeamId(id), IdentityRules.Confirm(source, [target]));
        Assert.Null(IdentityRules.Confirm(source, [target with { Id = "other" }]));
    }

    [Fact]
    public void SubstitutionAndInsertionUseNormalizedLabelLength()
    {
        Assert.Equal(0.75, HybridRanking.Lexical("York", "Cork"));
        Assert.Equal(0.8, HybridRanking.Lexical("Leds", "Leeds"), 6);
        Assert.Equal(0, HybridRanking.Lexical("...", "York"));
    }

    [Fact]
    public void EmptyNormalizedNamesAreNotEvidenceOfIdentity()
    {
        var squad = new Squad("Football", "England", "Men", "Senior");
        var target = new Hit("mun", "---", squad.Attributes(), 1);
        Assert.Null(IdentityRules.Confirm(new TeamLabel("?!", squad), [target]));
        Assert.Equal(0, HybridRanking.Lexical("?!", "---"));
        Assert.Equal(0, HybridRanking.Lexical("Arsenal", "---"));
    }

    [Fact]
    public void ExactNameRequiresAnUnambiguousSquad()
    {
        var squad = new Squad("Football", "England", "Men", "Senior");
        var label = new TeamLabel("Leeds United", squad);
        var target = new Hit("lee", "LEEDS-UNITED", squad.Attributes(), 1);
        Assert.Equal(new TeamId("lee"), IdentityRules.Confirm(label, [target]));
        Assert.Null(IdentityRules.Confirm(label, [target, target with { Id = "other" }]));
    }

    [Fact]
    public void ConfirmedAliasRequiresAllSquadAttributes()
    {
        var attributes = new Dictionary<string, string>
        {
            ["country"] = "England",
            ["sport"] = "Football",
            ["gender"] = "Men",
            ["age"] = "Senior"
        }.ToImmutableDictionary();
        var source = new TeamLabel("Man. Utd", Squad.From(attributes));
        var target = new Hit("mun", "Manchester United", attributes, 1);
        Assert.Equal(new TeamId("mun"), IdentityRules.Confirm(source, [target]));
        Assert.Null(IdentityRules.Confirm(source with { Squad = source.Squad with { Sport = null } }, [target]));
        Assert.Null(IdentityRules.Confirm(source, [target with { Metadata = attributes.SetItem("age", "U19") }]));
        Assert.Null(IdentityRules.Confirm(source, [target with { Metadata = attributes.SetItem("gender", "Women") }]));
        Assert.Equal(1, HybridRanking.Lexical("Man. Utd", "man utd"));
        Assert.Equal(0.8, HybridRanking.Lexical("Leeds", "Leds"), 6);
    }
}
