using Microsoft.Extensions.Options;

using SealVector.Embeddings;

namespace SealVector.Tests;

internal static class ProviderFactory
{
    internal static IEmbeddingProvider CreateHosted(IHttpClientFactory clients, IOptions<OpenAiOptions> settings,
        IEmbeddingDecoder decoder) => new OpenAiProvider(clients, settings, decoder);

    internal static IEmbeddingProvider Create(out StubProvider recorder, EmbeddingBatch? response = null)
    {
        recorder = new StubProvider { Response = response };
        return recorder;
    }
}
