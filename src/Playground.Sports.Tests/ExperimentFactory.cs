using Microsoft.Extensions.Options;

using Playground.Abstractions.Experiments;
using Playground.Logic.Experiments;
using Playground.Logic.Matching;
using Playground.Models.Experiments;
using Playground.Sports.Reporting;

namespace Playground.Sports.Tests;

internal static class ExperimentFactory
{
    internal static IExperimentRunner Create(LeagueStore storage, TextWriter output, ExperimentPlan plan)
    {
        var spaces = new ExperimentSpaces(new("football", 2), [new("league", 2)]);
        var report = Report(output);
        return new ExperimentRunner(storage, plan.RequiresEmbeddings ? [storage] : [],
            Evaluate(report), Measure(report), plan.Review ? [Review(storage, report)] : [],
            report, Options.Create(spaces));
    }

    private static IExperimentEvaluation Evaluate(IExperimentReport report) => new Evaluation(report);

    private static IExperimentStudy Measure(IExperimentReport report) => new Study(report);

    private static IReviewEvaluation Review(LeagueStore storage, IExperimentReport report) =>
        new ReviewReport(storage, report);

    private static IExperimentReport Report(TextWriter output) => new TextExperimentReport(output);
}
