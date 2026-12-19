using Sports;

namespace SealVector.Tests;

public sealed class CorpusTests
{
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
        var squad = new Squad("Football", "England", "Men", "Senior");
        var team = new CorpusRow("Manchester United", squad.Attributes(), "mun");
        var roster = new Dictionary<string, string> { ["team"] = team.Text, ["position"] = "Forward" };
        var player = new CorpusRow("Alex Ward", roster, "player-1");
        var query = new CorpusRow("United", new Dictionary<string, string>(), Expected: "");
        return new CorpusFile([team], [], [player], [query]);
    }
}
