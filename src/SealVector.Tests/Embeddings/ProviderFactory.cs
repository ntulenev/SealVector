using Microsoft.Extensions.Options;

using SealVector.Abstractions.Embeddings;
using SealVector.Embeddings;
using SealVector.Embeddings.Protocol;
using SealVector.Models.Embeddings;

namespace SealVector.Tests.Embeddings;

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
