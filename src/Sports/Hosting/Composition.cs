using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SealVector;
using SealVector.Embeddings;

namespace Sports.Hosting;

/// <summary>Configures only the live capabilities requested by this experiment.</summary>
internal static class Composition
{
    internal static IHost Build(ExperimentPlan plan)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        var key = plan.RequiresEmbeddings || plan.Review ? builder.Configuration[OpenAiOptions.KEY] : null;
        Register(builder.Services, plan, key);
        return builder.Build();
    }

    internal static void Register(IServiceCollection services, ExperimentPlan plan, string? key)
    {
        const string CACHE = ".sealvector";
        services.AddSingleton<ISportsStore>(_ => new SportsStore(AppContext.BaseDirectory, CACHE));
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
            const string REVIEW_MODEL = "gpt-4.1-mini";
            services.AddSingleton<ITeamReviewer, ChatTeamReviewer>();
            services.AddSingleton<IChatClient>(sp =>
            {
                var options = sp.GetRequiredService<IOptions<OpenAiOptions>>();
                return new OpenAI.Chat.ChatClient(REVIEW_MODEL, options.Value.ApiKey!).AsIChatClient();
            });
        }
    }
}
