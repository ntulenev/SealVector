using Microsoft.Extensions.Options;

using SealVector;
using SealVector.Embeddings;

namespace Playground.Hosting;

/// <summary>Composes the loopback playground and optional live provider.</summary>
internal static class Composition
{
    internal static void Register(WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var configuration = builder.Configuration;
        const string LIVE = "EnableOpenAI";
        var enabled = configuration.GetValue<bool>(LIVE);
        var key = enabled ? configuration[OpenAiOptions.KEY] : null;
        services.AddOptions<OpenAiOptions>().Configure(o => o.ApiKey = key)
            .Validate(o => !enabled || !string.IsNullOrWhiteSpace(o.ApiKey), "Set OPENAI_API_KEY for live requests.")
            .ValidateOnStart();
        services.AddHttpClient();
        services.AddSingleton<IEmbeddingDecoder, EmbeddingDecoder>();
        services.AddSingleton<IEmbeddingProvider>(sp => new SportsProvider(
            new OpenAiProvider(sp.GetRequiredService<IHttpClientFactory>(),
                sp.GetRequiredService<IOptions<OpenAiOptions>>(),
                sp.GetRequiredService<IEmbeddingDecoder>())));
        services.AddSingleton<IVectorDatabase>(_ => SportsSeed.Create());
    }
}
