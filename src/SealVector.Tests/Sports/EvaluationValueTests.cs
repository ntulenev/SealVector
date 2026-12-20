using Playground.Models.Matching;

using SealVector.Resolution.Contracts.Matching;
using SealVector.Resolution.Contracts.Roster;

namespace SealVector.Tests.Sports;

[Trait("Category", "Unit")]
public sealed class EvaluationValueTests
{
    [Fact]
    public void MismatchedPredictionsCannotProducePartialStatistics()
    {
        var squad = Squad.FromFields("Football", "England", "Men", "Senior");
        var team = new TeamId("lee");
        Example[] examples = [new(new("Leeds", squad), team), new(new("Absent", squad), null)];
        Assert.Throws<ArgumentException>(() => new DecisionTotals(examples, [team]));
        Assert.Throws<ArgumentException>(() => new RankingTotals(examples, [[]]));
        Assert.Throws<ArgumentException>(() => new RankingTotals(examples, [[], []]));
        var outcomes = new DecisionTotals(examples, [team, team]);
        Assert.Equal(2, outcomes.Accepted);
        Assert.Equal(1, outcomes.Correct);
        Assert.Equal(1, outcomes.FalseLinks);
        Assert.Equal(0, outcomes.Deferred);
        var ranks = new RankingTotals(examples, [[new("lee", "Leeds United", squad.Attributes(), 1)], []]);
        Assert.Equal(1, ranks.Total);
        Assert.Equal(1, ranks.First);
        Assert.Equal(1, ranks.Top);
        Assert.Empty(ranks.Mistakes);
    }

    [Fact]
    public void ReviewUsageAccumulatesPromptAndCompletionCountsIndependently()
    {
        var usage = new ReviewUsage(20, 2);
        Assert.Equal(new ReviewUsage(51, 5), usage.Add(new(31, 3)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReviewUsage(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReviewUsage(0, -1));
        Assert.Throws<OverflowException>(() => usage.Add(new(long.MaxValue, 0)));
        Assert.Throws<OverflowException>(() => usage.Add(new(0, long.MaxValue)));
    }
}
