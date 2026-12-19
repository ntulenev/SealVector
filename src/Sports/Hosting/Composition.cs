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
        builder.Services.AddHttpClient();
        builder.Services.AddSingleton<IEmbeddingDecoder, EmbeddingDecoder>();
        builder.Services.AddSingleton<IEmbeddingProvider, OpenAiProvider>();
        return builder.Build();
    }
}
