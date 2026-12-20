using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Playground.Abstractions.Experiments;
using Playground.Infrastructure.Storage;
using Playground.Logic.Experiments;
using Playground.Logic.Matching;
using Playground.Models.Experiments;
using Playground.Sports.Reporting;

using SealVector.Abstractions.Embeddings;
using SealVector.Embeddings;
using SealVector.Embeddings.Hosting;
using SealVector.Resolution.Hosting;

namespace Playground.Sports.Hosting;

/// <summary>
/// Configures only the live capabilities requested by this experiment.
/// </summary>
internal static class Composition
{
    /// <summary>
    /// Builds the command-line host with the adapters selected by the experiment plan.
    /// </summary>
    /// <param name="plan">
    /// Experiments and provider modes selected at startup.
    /// </param>
    internal static IHost Build(ExperimentPlan plan)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        var key = plan.RequiresEmbeddings || plan.Review ? builder.Configuration[OpenAiOptions.KEY] : null;
        Register(builder.Services, plan, key);
        return builder.Build();
    }

    /// <summary>
    /// Registers corpus storage and the providers required by the selected experiments.
    /// </summary>
    /// <param name="services">
    /// Service collection for the current host.
    /// </param>
    /// <param name="plan">
    /// Experiments and provider modes selected at startup.
    /// </param>
    /// <param name="key">
    /// Provider credential when live requests are enabled.
    /// </param>
    internal static void Register(IServiceCollection services, ExperimentPlan plan, string? key)
    {
        const string CACHE = ".sealvector";
        services.AddSingleton<ISportsStore>(_ => new SportsStore(AppContext.BaseDirectory, CACHE));
        const int COMPACT = 256;
        const int MEDIUM = 512;
        var spaces = new ExperimentSpaces(new(OpenAiOptions.SMALL, COMPACT),
            [new(OpenAiOptions.SMALL, MEDIUM), new(OpenAiOptions.SMALL, OpenAiOptions.SMALL_WIDTH),
                new(OpenAiOptions.LARGE, COMPACT)]);
        services.AddSingleton(Options.Create(spaces));
        services.AddSingleton<IExperimentReport>(_ => new TextExperimentReport(Console.Out));
        services.AddSingleton<IExperimentEvaluation, Evaluation>();
        services.AddSingleton<IExperimentStudy, Study>();
        services.AddTransient<IExperimentRunner, ExperimentRunner>();
        if (plan.RequiresEmbeddings || plan.Review)
        {
            services.AddOpenAiAccess(key);
        }
        if (plan.RequiresEmbeddings)
        {
            services.AddEmbeddingTransport();
            services.AddSingleton<IEmbeddingProvider, OpenAiProvider>();
        }
        if (plan.Review)
        {
            services.AddTeamReview();
            services.AddSingleton<IReviewEvaluation, ReviewReport>();
        }
    }
}
