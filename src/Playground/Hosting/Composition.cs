using Microsoft.Extensions.Options;

using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

using Playground.Abstractions.Fixtures;
using Playground.Infrastructure.Embedding;
using Playground.Infrastructure.Fixtures;
using Playground.Logic.Embedding;
using Playground.Logic.Seeding;
using Playground.Models.Embedding;
using Playground.Routing.Routes;

using SealVector.Abstractions.Analysis;
using SealVector.Abstractions.Collections;
using SealVector.Abstractions.Embeddings;
using SealVector.Abstractions.Search;
using SealVector.Collections;
using SealVector.Embeddings;
using SealVector.Embeddings.Hosting;
using SealVector.Logic.Analysis;
using SealVector.Logic.Collections;
using SealVector.Logic.Embeddings;
using SealVector.Logic.Search;
using SealVector.Resolution.Contracts.Matching;
using SealVector.Resolution.Hosting;
using SealVector.Resolution.Matching;

namespace Playground.Hosting;

/// <summary>
/// Composes the loopback playground and optional live provider.
/// </summary>
internal static class Composition
{
    /// <summary>
    /// Builds the web application and maps the HTTP pipeline without opening a listening socket.
    /// </summary>
    /// <param name="args">
    /// Host configuration overrides from the command line.
    /// </param>
    internal static WebApplication Build(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        Register(builder);
        var app = builder.Build();
        app.Use(ApiErrors.HandleAsync);
        app.UseDefaultFiles();
        app.UseStaticFiles();
        app.MapCollections();
        app.MapResolution();
        return app;
    }

    /// <summary>
    /// Binds host settings and wires the Playground services, adapters and telemetry.
    /// </summary>
    /// <param name="builder">
    /// Web host builder providing configuration and services.
    /// </param>
    internal static void Register(WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var configuration = builder.Configuration;
        const string LIVE = "EnableOpenAI";
        var enabled = configuration.GetValue<bool>(LIVE);
        const string TELEMETRY = "EnableTelemetry";
        if (configuration.GetValue<bool>(TELEMETRY))
        {
            services.AddOpenTelemetry()
                .WithTracing(tracing => tracing.AddSource(MeasuredSearch.SOURCE).AddOtlpExporter())
                .WithMetrics(metrics => metrics.AddMeter(MeasuredSearch.SOURCE).AddOtlpExporter());
        }
        services.AddKeyedSingleton<IEmbeddingProvider, TrigramProvider>(EmbeddingSettings.LOCAL_MODEL);
        const string REVIEW = "EnableReview";
        var review = configuration.GetValue<bool>(REVIEW);
        if (enabled || review)
        {
            services.AddOpenAiAccess(configuration[OpenAiOptions.KEY]);
        }
        if (review)
        {
            services.AddTeamReview();
        }
        services.AddSingleton<ITeamResolution, TeamResolver>();
        const string HOSTED = "hosted";
        if (enabled)
        {
            services.AddEmbeddingTransport();
            services.AddKeyedSingleton<IEmbeddingProvider, OpenAiProvider>(CachedEmbeddings.RAW);
            services.AddKeyedSingleton<IEmbeddingProvider, CachedEmbeddings>(HOSTED);
        }
        else
        {
            services.AddKeyedSingleton<IEmbeddingProvider, OfflineProvider>(HOSTED);
        }
        services.AddSingleton<IEmbeddingProvider>(sp => new SportsProvider(
            sp.GetRequiredKeyedService<IEmbeddingProvider>(EmbeddingSettings.LOCAL_MODEL),
            sp.GetRequiredService<ICapturedEmbeddings>(),
            sp.GetRequiredKeyedService<IEmbeddingProvider>(HOSTED)));
        services.AddSingleton<ISeedSource, SeedSource>();
        services.AddSingleton<ICapturedEmbeddings, CapturedEmbeddings>();
        services.AddSingleton<ICatalogSeed, SportsSeed>();
        services.AddSingleton(Options.Create(new EmbeddingSettings(enabled)));
        services.AddSingleton<IEmbeddingDirectory, EmbeddingDirectory>();
        services.AddSingleton<IEmbeddingInfoService, EmbeddingInfoService>();
        RegisterOperations(services);
        services.AddSingleton<IVectorCatalog>(sp =>
        {
            IVectorCatalog catalog = new VectorDatabase();
            sp.GetRequiredService<ICatalogSeed>().Populate(catalog);
            return catalog;
        });
    }

    /// <summary>
    /// Registers the collection workflows and their shared analysis implementation.
    /// </summary>
    /// <param name="services">
    /// Service collection for the current host.
    /// </param>
    internal static void RegisterOperations(IServiceCollection services)
    {
        services.AddSingleton<IIndexLookup>(sp => sp.GetRequiredService<IVectorCatalog>());
        services.AddSingleton<IImportService, ImportService>();
        services.AddKeyedSingleton<ISearchService, SearchService>(MeasuredSearch.ENGINE);
        services.AddSingleton<ISearchService, MeasuredSearch>();
        services.AddSingleton<ICollectionService, CollectionService>();
        services.AddSingleton<IRecordService, RecordService>();
        services.AddSingleton<IInteractiveAnalysis, CollectionAnalysis>();
        services.AddSingleton<ICollectionAnalysis>(sp => sp.GetRequiredService<IInteractiveAnalysis>());
    }
}
