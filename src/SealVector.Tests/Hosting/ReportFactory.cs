using Playground.Abstractions.Experiments;
using Playground.Logic.Matching;
using Playground.Sports.Reporting;

using SealVector.Resolution.Contracts.Matching;

namespace SealVector.Tests.Hosting;

internal static class ReportFactory
{
    internal static IExperimentEvaluation EvaluationFor(TextWriter writer) => new Evaluation(Create(writer));

    internal static IReviewEvaluation ReviewFor(ITeamReviewPolicy policy, TextWriter writer) =>
        new ReviewReport(policy, Create(writer));

    internal static IExperimentReport Create(TextWriter writer) => new TextExperimentReport(writer);
}
