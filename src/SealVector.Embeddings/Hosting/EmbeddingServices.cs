using Microsoft.Extensions.DependencyInjection;

using SealVector.Embeddings.Protocol;

namespace SealVector.Embeddings.Hosting;

/// <summary>
/// Shares the credential and HTTP setup used by the two composition roots.
/// </summary>
public static class EmbeddingServices
{
    /// <summary>
    /// Requires a configured key on startup for explicitly selected OpenAI operations.
    /// </summary>
    /// <param name="services">
    /// Host service registrations.
    /// </param>
    /// <param name="key">
    /// Credential read by the host.
    /// </param>
    public static void AddOpenAiAccess(this IServiceCollection services, string? key)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddOptions<OpenAiOptions>().Configure(options => options.ApiKey = key)
            .Validate(options => !string.IsNullOrWhiteSpace(options.ApiKey), "Set OPENAI_API_KEY for live requests.")
            .ValidateOnStart();
    }

    /// <summary>
    /// Registers the HTTP factory and indexed response decoder for hosted embeddings.
    /// </summary>
    /// <param name="services">
    /// Host service registrations.
    /// </param>
    public static void AddEmbeddingTransport(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddHttpClient();
        services.AddSingleton<IEmbeddingDecoder, EmbeddingDecoder>();
    }
}
