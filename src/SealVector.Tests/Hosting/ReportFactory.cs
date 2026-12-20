using Playground.Abstractions.Experiments;
using Playground.Sports.Reporting;

namespace SealVector.Tests.Hosting;

internal static class ReportFactory
{
    internal static IExperimentReport Create(TextWriter writer) => new TextExperimentReport(writer);
}
