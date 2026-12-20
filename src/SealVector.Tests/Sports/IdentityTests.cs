using System.Collections.Immutable;

using SealVector.Models.Search;
using SealVector.Resolution.Competitions;
using SealVector.Resolution.Contracts.Matching;
using SealVector.Resolution.Contracts.Roster;
using SealVector.Resolution.Matching;
using SealVector.Resolution.Roster;

namespace SealVector.Tests.Sports;

[Trait("Category", "Unit")]
public sealed class IdentityTests
{
    [Fact]
    public void PlayerIdentityRequiresTheTeamPositionAndUniqueName()
    {
        var team = new TeamId("mun");
        var player = new Player(new("ward"), "Alex Ward", team, new("Goalkeeper"));
        PlayerId? Resolve(string name, TeamId club, string role, params Player[] players)
        {
            return IdentityRules.ConfirmPlayer(name, club,
                string.IsNullOrWhiteSpace(role) ? null : new PlayerPosition(role), players);
        }

        Assert.Equal(player.Id, Resolve("alex-ward", team, "Goalkeeper", player));
        Assert.Null(Resolve("Alex Ward", new("lee"), "Goalkeeper", player));
        Assert.Null(Resolve("Alex Ward", team, "Forward", player));
        Assert.Null(Resolve("Alex Ward", team, "", player));
        Assert.Null(Resolve("Alex Park", team, "Goalkeeper", player));
        Assert.Null(Resolve("---", team, "Goalkeeper", player));
        Assert.Null(Resolve("---", team, "Goalkeeper", player with { Text = "?" }));
        Assert.Throws<ArgumentException>(() => new PlayerPosition(""));
        Assert.Null(Resolve("Alex Ward", team, "Goalkeeper", player, player with { Id = new("other") }));
    }

    [Fact]
    public void ChampionshipsWithSharedNamesRemainSeparate()
    {
        var league = new Championship(new("epl"), "Premier League", new("Football"), new("League"));
        ChampionshipId? Resolve(string name, string sport, string format, params Championship[] cups)
        {
            return IdentityRules.ConfirmChampionship(name,
                string.IsNullOrWhiteSpace(sport) ? null : new SportName(sport),
                string.IsNullOrWhiteSpace(format) ? null : new CompetitionFormat(format), cups);
        }

        Assert.Equal(league.Id, Resolve("PREMIER-LEAGUE", "Football", "League", league));
        Assert.Null(Resolve("Premier League", "Rugby", "League", league));
        Assert.Null(Resolve("Premier League", "Football", "Cup", league));
        Assert.Null(Resolve("Premier League", "Football", "", league));
        Assert.Null(Resolve("Premier League", "", "League", league));
        Assert.Null(Resolve("Championship", "Football", "League", league));
        Assert.Null(Resolve("---", "Football", "League", league));
        Assert.Null(Resolve("---", "Football", "League", league with { Text = "?" }));
        Assert.Throws<ArgumentException>(() => new SportName(""));
        Assert.Throws<ArgumentException>(() => new CompetitionFormat(""));
        Assert.Null(Resolve("Premier League", "Football", "League", league, league with { Id = new("other") }));
    }

    [Theory]
    [InlineData("Man City", "mci", "Manchester City")]
    [InlineData("Manchester Utd FC", "mun", "Manchester United")]
    [InlineData("Leeds Utd", "lee", "Leeds United")]
    public void RegisteredAliasesRequireTheirSpecificTarget(string label, string id, string club)
    {
        var squad = Squad.FromFields("Football", "England", "Men", "Senior");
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
        var squad = Squad.FromFields("Football", "England", "Men", "Senior");
        var target = new Hit("mun", "---", squad.Attributes(), 1);
        Assert.Null(IdentityRules.Confirm(new TeamLabel("?!", squad), [target]));
        Assert.Equal(0, HybridRanking.Lexical("?!", "---"));
        Assert.Equal(0, HybridRanking.Lexical("Arsenal", "---"));
    }

    [Fact]
    public void ExactNameRequiresAnUnambiguousSquad()
    {
        var squad = Squad.FromFields("Football", "England", "Men", "Senior");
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
        Assert.Null(IdentityRules.Confirm(source, [target with { Text = "York City" }]));
        Assert.Null(IdentityRules.Confirm(source with { Squad = source.Squad with { Sport = null } }, [target]));
        Assert.Null(IdentityRules.Confirm(source, [target with { Metadata = attributes.SetItem("age", "U19") }]));
        Assert.Null(IdentityRules.Confirm(source, [target with { Metadata = attributes.SetItem("gender", "Women") }]));
        Assert.Equal(1, HybridRanking.Lexical("Man. Utd", "man utd"));
        Assert.Equal(0.8, HybridRanking.Lexical("Leeds", "Leds"), 6);
    }
}
