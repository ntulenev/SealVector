using Sports;

namespace SealVector.Tests;

internal static class ReportFactory
{
    internal static IExperimentReport Create(TextWriter writer) => new TextExperimentReport(writer);
}
