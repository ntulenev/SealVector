using Playground.Logic.Matching;
using Playground.Models.Roster;

using SealVector.Resolution.Contracts.Roster;

namespace Playground.Logic.Tests;

[Trait("Category", "Unit")]
public sealed class StudyTests
{
    [Fact]
    public void ContextKeepsTeamAndQueryOrderWithoutLeakingExpectedAnswers()
    {
        var squad = Squad.FromFields("Football", "England", "Men", "Senior");
        var team = new Team(new("mun"), "Manchester United", squad);
        var corpus = new Corpus([team], [], [],
            [new(new("Man Utd", squad with { Age = null }), team.Id), new(new("City", squad), null)]);

        Assert.Equal([
            "Manchester United | Senior | England | Men | Football",
            "Man Utd | England | Men | Football",
            "City | Senior | England | Men | Football"
        ], Study.ContextLabels(corpus));
    }
}
