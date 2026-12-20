using Playground.Sports.Experiments;

using SealVector.Resolution.Competitions;
using SealVector.Resolution.Contracts.Roster;
using SealVector.Resolution.Roster;

namespace SealVector.Tests.Sports;

[Trait("Category", "Unit")]
public sealed class RosterValueTests
{
    [Fact]
    public void UnknownAttributesAreOmittedAndKnownLabelsMatchExactly()
    {
        var squad = Squad.FromFields("Football", " ", null, "Senior");
        Assert.False(squad.Complete);
        Assert.Equal(["age", "sport"], squad.Attributes().Keys.Order());
        Assert.Equal(squad, Squad.From(squad.Attributes()));
        Assert.NotEqual(squad, squad with { Sport = new("football") });
        Assert.Throws<ArgumentException>(() => new CountryName(" "));
        Assert.Throws<ArgumentException>(() => new AgeGroup(""));
        Assert.Throws<ArgumentException>(() => new SquadCategory(" "));
        Assert.Equal("League", new CompetitionFormat("League").Value);
        Assert.Equal("Forward", new PlayerPosition("Forward").Value);
    }

    [Fact]
    public void ReplaySizeIncludesEachTranslationAndRejectsImpossibleCounts()
    {
        Assert.True(default(TranslationCount).IsBase);
        Assert.Equal(3, new TranslationCount(1).TotalFor(["United", "City"]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TranslationCount(-1));
        Assert.Throws<OverflowException>(() => new TranslationCount(int.MaxValue).TotalFor(["United"]));
    }
}
