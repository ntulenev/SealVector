using Playground.Models.Matching;
using Playground.Models.Roster;

using SealVector.Models.Search;
using SealVector.Resolution.Contracts.Roster;

namespace Playground.Models.Tests;

[Trait("Category", "Unit")]
public sealed class RosterTests
{
    [Fact]
    public void CorpusRetainsItsRosterAndRejectsUnknownTeamReferences()
    {
        var squad = Squad.FromFields("Football", "England", "Men", "Senior");
        var york = new Team(new("york"), "York City", squad);
        var sample = new Example(new("York", squad), york.Id);
        Team[] teams = [york];
        var corpus = new Corpus(teams, [], [], [sample]);
        teams[0] = new Team(new("hull"), "Hull City", squad);
        Assert.Equal(["York City", "York"], corpus.Labels());
        Assert.Throws<InvalidDataException>(() => new Corpus(teams, [], [], [sample]));
        Assert.Throws<InvalidDataException>(() => new Corpus([york, york], [], [], [sample]));
        Assert.Throws<InvalidDataException>(() => new Corpus([york], [], [], []));
    }

    [Fact]
    public void ACorrectSecondPlaceCountsTowardsRecallAndRemainsAFirstPlaceMiss()
    {
        var squad = Squad.FromFields("Football", "England", "Men", "Senior");
        var york = new TeamId("york");
        Example[] queries = [new(new("York", squad), york), new(new("Unknown", squad), null)];
        Hit[] hits = [new("hull", "Hull City", squad.Attributes(), 1),
            new("york", "York City", squad.Attributes(), 0.9)];
        var ranks = new RankingTotals(queries, [hits, []]);
        Assert.Equal(1, ranks.Total);
        Assert.Equal(0, ranks.First);
        Assert.Equal(1, ranks.Top);
        Assert.Equal((queries[0], hits[0]), Assert.Single(ranks.Mistakes));
        var decisions = new DecisionTotals(queries, [york, null]);
        Assert.Equal(1, decisions.Correct);
        Assert.Equal(1, decisions.Accepted);
        Assert.Equal(1, decisions.Deferred);
        Assert.Equal(0, decisions.FalseLinks);
    }
}
