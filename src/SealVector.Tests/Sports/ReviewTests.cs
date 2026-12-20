using System.Collections.Immutable;
using System.Text.Json;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

using Playground.Models.Matching;

using SealVector.Models.Collections;
using SealVector.Models.Search;
using SealVector.Resolution.Adapters;
using SealVector.Resolution.Contracts.Matching;
using SealVector.Resolution.Contracts.Roster;
using SealVector.Resolution.Matching;
using SealVector.Tests.Hosting;

namespace SealVector.Tests.Sports;

[Trait("Category", "Unit")]
public sealed class ReviewTests
{
    [Theory]
    [InlineData("mun", "mun")]
    [InlineData("mun-u21", null)]
    [InlineData("MUN", null)]
    [InlineData(null, null)]
    public void ReviewAcceptsOnlyAnExactShortlistedId(string? proposal, string? expected)
    {
        Hit[] compatible = [new("mun", "Manchester United", ImmutableDictionary<string, string>.Empty, 0.9)];
        Assert.Equal(expected, Review.AcceptedId(compatible, new ReviewAnswer(proposal, new(1, 1)))?.Value);
    }

    [Theory]
    [InlineData("  mun  ", "mun")]
    [InlineData("NONE", null)]
    [InlineData("MUN", null)]
    [InlineData("mun-w", null)]
    [InlineData("sixth", "sixth")]
    [InlineData("mun plus commentary", null)]
    public async Task ReviewSkipsIncompatibleSquadsBeforeLimitingCandidatesAsync(string reply, string? expected)
    {
        var label = new TeamLabel("Man United AFC", _squad);
        var women = _squad with { Gender = new("Women") };
        Hit[] ranking =
        [
            new("mun-w", "Manchester United Women", women.Attributes(), 1),
            new("mun", "Manchester United", _squad.Attributes(), 0.9),
            new("mun-2", "United Women II", women.Attributes(), 0.8),
            new("mun-3", "United Women III", women.Attributes(), 0.7),
            new("mun-4", "United Women IV", women.Attributes(), 0.6),
            new("sixth", "FC United of Manchester", _squad.Attributes(), 0.5)
        ];
        await using var container = Build(messages =>
        {
            Assert.Equal([ChatRole.System, ChatRole.User], messages.Select(message => message.Role));
            using var document = JsonDocument.Parse(messages[1].Text);
            var prompt = document.RootElement;
            Assert.Equal(["Metadata", "Text", "candidates"],
                prompt.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
            Assert.Equal(label.Text, prompt.GetProperty("Text").GetString());
            var candidates = prompt.GetProperty("candidates").EnumerateArray().ToArray();
            Assert.Equal(["mun", "sixth"], candidates.Select(c => c.GetProperty("Id").GetString()));
            Assert.All(candidates, item => Assert.Equal(["Id", "Text"], item.EnumerateObject().Select(p => p.Name)));
            return reply;
        });
        var reviewer = container.GetRequiredService<ITeamReviewPolicy>();
        var decision = await reviewer.DecideAsync(label, ranking, default);
        Assert.True(decision.Requested);
        Assert.Equal(expected, decision.Team?.Value);
        Assert.Equal(23, decision.Usage.Input);
        Assert.Equal(2, decision.Usage.Output);
    }

    [Fact]
    public async Task ConfirmedMissingAndCanceledCasesNeverContactChatAsync()
    {
        await using var container = Build(_ => throw new InvalidOperationException("Unexpected chat request."));
        var reviewer = container.GetRequiredService<ITeamReviewPolicy>();
        var source = new TeamLabel("Man Utd", _squad);
        Hit[] ranking = [new("mun", "Manchester United", _squad.Attributes(), 1)];
        var match = await reviewer.DecideAsync(source, ranking, default);
        Assert.Equal(new ReviewDecision(new TeamId("mun"), false, default), match);
        var incomplete = source with { Squad = _squad with { Age = null } };
        Assert.Equal(new ReviewDecision(null, false, default),
            await reviewer.DecideAsync(source with { Text = "---" }, ranking, default));
        Assert.Equal(new ReviewDecision(null, false, default),
            await reviewer.DecideAsync(incomplete, ranking, default));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            reviewer.DecideAsync(source, ranking, new CancellationToken(true)));
    }

    [Fact]
    public async Task AbsentUsageDoesNotDiscardAValidDecisionAsync()
    {
        await using var container = Build(_ => "mun", reportUsage: false);
        var reviewer = container.GetRequiredService<ITeamReviewPolicy>();
        Hit[] ranking = [new("mun", "Manchester United", _squad.Attributes(), 1)];
        var decision = await reviewer.DecideAsync(new("United FC", _squad), ranking, default);
        Assert.Equal(new ReviewDecision(new TeamId("mun"), true, default), decision);
    }

    [Fact]
    public void SampleRequiresAnAlignedRosterAndFreezesProviderOutput()
    {
        Example[] queries = [new(new("United", _squad), null)];
        VectorRecord[] clubs = [new("mun", "Manchester United", [1, 0], _squad.Attributes())];
        float[] vector = [1, 0];
        var sample = new ExperimentSample(queries, clubs, [vector]);
        vector[0] = 0;
        Assert.Equal(1, sample.Queries[0][0]);
        Assert.Throws<ArgumentException>(() => new ExperimentSample(queries, [], [vector]));
        Assert.Throws<ArgumentException>(() => new ExperimentSample([], clubs, []));
        Assert.Throws<ArgumentException>(() => new ExperimentSample(queries, clubs, []));
    }

    [Fact]
    public void AmbiguousFirstLabelShowsCandidatesWithoutConfirmingAnAlias()
    {
        Example[] queries = [new(new("United", _squad), null)];
        VectorRecord[] clubs = [new("mun", "Manchester United", [1, 0], _squad.Attributes())];
        using var output = new StringWriter();
        ReportFactory.EvaluationFor(output).ShowRankings(new(queries, clubs, [[1, 0]]), true);
        Assert.Contains("Manchester United", output.ToString());
        Assert.Contains("review", output.ToString());
        Assert.DoesNotContain("confirmed alias", output.ToString());
    }

    [Fact]
    public async Task ReviewReportsOnlySubmittedLabelsAndCountsAbstentionsAsync()
    {
        var answers = new Queue<string>(["mun", "NONE"]);
        await using var container = Build(_ => answers.Dequeue());
        var reviewer = container.GetRequiredService<ITeamReviewPolicy>();
        Example[] cases =
        [
            new(new("Man Utd", _squad), new("mun")),
            new(new("Manchester Red", _squad), new("mun")),
            new(new("Harbor", _squad), null)
        ];
        VectorRecord[] clubs = [new("mun", "Manchester United", [1, 0], _squad.Attributes())];
        using var report = new StringWriter();
        var sample = new ExperimentSample(cases, clubs, [[1, 0], [1, 0], [1, 0]]);
        await ReportFactory.ReviewFor(reviewer, report).RunAsync(sample, false, default);
        Assert.DoesNotContain("Man Utd", report.ToString());
        Assert.Contains("Manchester Red -> mun", report.ToString());
        Assert.Contains("Harbor -> defer", report.ToString());
        Assert.Contains("Review tokens 46 in, 4 out", report.ToString());
        Assert.Contains("Rules with review: correct 2/2, deferred 1", report.ToString());
    }

    [Theory]
    [InlineData(true, "york")]
    [InlineData(false, "club-0")]
    public async Task ReviewShortlistFollowsTheChosenRankingModeAsync(bool hybrid, string first)
    {
        var clubs = Enumerable.Range(0, ReviewDecision.SHORTLIST)
            .Select(i => new VectorRecord($"club-{i}", $"Town {i}", [1, 0], _squad.Attributes()))
            .Append(new VectorRecord("york", "York City", [1, 1], _squad.Attributes())).ToArray();
        await using var container = Build(messages =>
        {
            using var document = JsonDocument.Parse(messages.Single(m => m.Role == ChatRole.User).Text);
            var candidates = document.RootElement.GetProperty("candidates");
            Assert.Equal(ReviewDecision.SHORTLIST, candidates.GetArrayLength());
            Assert.Equal(first, candidates[0].GetProperty("Id").GetString());
            return hybrid ? "club-4" : "york";
        });
        var reviewer = container.GetRequiredService<ITeamReviewPolicy>();
        Example[] queries = [new(new("York Cty", _squad), new("york"))];
        using var report = new StringWriter();
        await ReportFactory.ReviewFor(reviewer, report).RunAsync(new(queries, clubs, [[1, 0]]), hybrid, default);
        Assert.Contains("York Cty -> defer", report.ToString());
    }

    [Fact]
    public async Task CancellationDuringReviewDiscardsTheAnswerAsync()
    {
        using var source = new CancellationTokenSource();
        await using var container = Build(_ =>
        {
            source.Cancel();
            return "mun";
        });
        var reviewer = container.GetRequiredService<ITeamReviewPolicy>();
        Hit[] ranking = [new("mun", "Manchester United", _squad.Attributes(), 1)];
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            reviewer.DecideAsync(new("United FC", _squad), ranking, source.Token));
    }

    private static ServiceProvider Build(Func<IReadOnlyList<ChatMessage>, string> reply, bool reportUsage = true)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IChatClient>(_ => new ReviewChatClient(reply, reportUsage));
        services.AddSingleton<ITeamReviewPolicy, Review>();
        services.AddSingleton<ITeamReviewer, ChatTeamReviewer>();
        return services.BuildServiceProvider();
    }

    private static readonly Squad _squad = Squad.FromFields("Football", "England", "Men", "Senior");
}
