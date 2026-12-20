using Microsoft.Extensions.Options;

using Playground.Abstractions.Experiments;
using Playground.Models.Experiments;
using Playground.Logic.Experiments;
using Playground.Sports.Reporting;

namespace Playground.Sports.Tests;

internal static class ExperimentFactory
{
    internal static IExperimentRunner Create(LeagueStore storage, TextWriter output, ExperimentPlan plan)
    {
        var spaces = new ExperimentSpaces(new("football", 2), [new("league", 2)]);
        return new ExperimentRunner(storage, plan.RequiresEmbeddings ? [storage] : [],
            plan.Review ? [storage] : [], Report(output), Options.Create(spaces));
    }

    private static IExperimentReport Report(TextWriter output) => new TextExperimentReport(output);
}
