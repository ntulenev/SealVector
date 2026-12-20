using SealVector.Embeddings.Protocol;

namespace SealVector.Embeddings.Tests;

internal static class DecoderFactory
{
    internal static IEmbeddingDecoder Create() => new EmbeddingDecoder();
}
