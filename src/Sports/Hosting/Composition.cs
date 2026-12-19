using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using SealVector;
using SealVector.Embeddings;

namespace Sports.Hosting;

/// <summary>Configures optional live API access for the sports demo.</summary>
internal static class Composition
{
    internal static IHost Build(bool live)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        var key = builder.Configuration[OpenAiOptions.KEY];
        builder.Services.AddOptions<OpenAiOptions>().Configure(o => o.ApiKey = key)
            .Validate(o => !live || !string.IsNullOrWhiteSpace(o.ApiKey), "Set OPENAI_API_KEY before a live run.")
            .ValidateOnStart();
        const string CACHE = ".sealvector";
        builder.Services.AddSingleton<ISportsStore>(_ => new SportsStore(AppContext.BaseDirectory, CACHE));
        builder.Services.AddHttpClient();
        builder.Services.AddSingleton<IEmbeddingDecoder, EmbeddingDecoder>();
        builder.Services.AddSingleton<IEmbeddingProvider, OpenAiProvider>();
        if (live)
        {
            const string REVIEW_MODEL = "gpt-4.1-mini";
            builder.Services.AddSingleton<ITeamReviewer, ChatTeamReviewer>();
            builder.Services.AddSingleton<IChatClient>(_ =>
                new OpenAI.Chat.ChatClient(REVIEW_MODEL, key!).AsIChatClient());
        }
        return builder.Build();
    }
}
