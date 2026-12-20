using System.IO.Abstractions;

using Microsoft.Extensions.Options;

using Playground.Abstractions.Experiments;
using Playground.Models.Experiments;
using Playground.Sports.Experiments;
using Playground.Sports.Reporting;
using Playground.Sports.Storage;

namespace Playground.Sports.Tests;

internal static class ExperimentFactory
{
    internal static ISportsStore Replay(string root, IFileSystem files) => new SportsStore(root, root, files);

    internal static IExperimentRunner Create(LeagueStore storage, TextWriter output, ExperimentPlan plan)
    {
        var spaces = new ExperimentSpaces(new("football", 2), [new("league", 2)]);
        return new ExperimentRunner(storage, plan.RequiresEmbeddings ? [storage] : [],
            plan.Review ? [storage] : [], Report(output), Options.Create(spaces));
    }

    private static IExperimentReport Report(TextWriter output) => new TextExperimentReport(output);
}
