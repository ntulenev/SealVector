using Playground.Models.Roster;
using Playground.Infrastructure.Storage;

using SealVector.Resolution.Contracts.Roster;

namespace SealVector.Tests.Sports;

[Trait("Category", "Unit")]
public sealed class CorpusTests
{
    [Fact]
    public void ExperimentCannotStartWithAnEmptyQuerySet()
    {
        var file = CreateFile() with { Queries = [] };
        Assert.Throws<InvalidDataException>(() => file.Resolve());
    }

    [Fact]
    public void MissingSectionsAndIncompleteRowsFailDuringResolution()
    {
        var file = CreateFile();
        var team = file.Teams[0];
        CorpusFile[] malformed =
        [
            file with { Teams = null! },
            file with { Championships = null! },
            file with { Players = null! },
            file with { Queries = null! },
            file with { Queries = [null!] },
            file with { Queries = [file.Queries[0] with { Text = " " }] },
            file with { Teams = [null!] },
            file with { Teams = [team with { Metadata = null! }] },
            file with { Teams = [team with { Text = " " }] },
            file with { Teams = [team with { Id = null }] },
            file with { Queries = [file.Queries[0] with { Expected = null }] }
        ];
        Assert.All(malformed, invalid => Assert.Throws<InvalidDataException>(() => invalid.Resolve()));
    }

    [Fact]
    public void IdsAreUniqueWithinEachRosterAndReferencesMustResolve()
    {
        var file = CreateFile();
        var cup = new CorpusRow("FA Cup", new Dictionary<string, string>
        {
            ["sport"] = "Football",
            ["format"] = "Knockout"
        }, "fa");
        var corpus = (file with { Championships = [cup] }).Resolve();
        var team = Assert.Single(corpus.Teams);
        var player = Assert.Single(corpus.Players);
        Assert.Equal("player-1", player.Id.Value);
        Assert.Equal("fa", Assert.Single(corpus.Championships).Id.Value);
        Assert.Throws<InvalidDataException>(() => new Corpus([], [], [], corpus.Queries));
        Assert.Throws<InvalidDataException>(() => new Corpus([team, team], [], [], corpus.Queries));
        var incomplete = team with { Squad = team.Squad with { Age = null } };
        Assert.Throws<InvalidDataException>(() => new Corpus([incomplete], [], [], corpus.Queries));
        Assert.Throws<InvalidDataException>(() => new Corpus([team], [], [player, player], corpus.Queries));
        Assert.Throws<InvalidDataException>(() => (file with { Championships = [cup, cup] }).Resolve());
        var unassigned = player with { Team = new TeamId("unknown") };
        Assert.Throws<InvalidDataException>(() => new Corpus([team], [], [unassigned], corpus.Queries));
    }

    [Fact]
    public void RosterResolvesTheCanonicalTeamAndKeepsGoldAnswersSeparate()
    {
        var file = CreateFile();
        var corpus = file.Resolve();
        var player = Assert.Single(corpus.Players);
        Assert.Equal(Assert.Single(corpus.Teams).Id, player.Team);
        var query = Assert.Single(corpus.Queries);
        Assert.Null(query.Expected);
        Assert.False(query.Source.Squad.Complete);
        file.Teams[0] = file.Teams[0] with { Text = "Changed" };
        Assert.Equal("Manchester United", corpus.Teams[0].Text);
    }

    [Fact]
    public void UnknownOrAmbiguousRosterReferencesAreRejected()
    {
        var file = CreateFile();
        var other = file.Teams[0] with { Id = "mun-u19" };
        Assert.Throws<InvalidDataException>(() => (file with { Teams = [] }).Resolve());
        Assert.Throws<InvalidDataException>(() => (file with { Teams = [file.Teams[0], other] }).Resolve());
        var absent = file.Queries[0] with { Expected = "unknown" };
        Assert.Throws<InvalidDataException>(() => (file with { Queries = [absent] }).Resolve());
    }

    private static CorpusFile CreateFile()
    {
        var squad = Squad.FromFields("Football", "England", "Men", "Senior");
        var team = new CorpusRow("Manchester United", squad.Attributes(), "mun");
        var roster = new Dictionary<string, string> { ["team"] = team.Text, ["position"] = "Forward" };
        var player = new CorpusRow("Alex Ward", roster, "player-1");
        var query = new CorpusRow("United", new Dictionary<string, string>(), Expected: "");
        return new CorpusFile([team], [], [player], [query]);
    }
}
