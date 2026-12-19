namespace SealVector.Tests;

internal static class ProviderFactory
{
    internal static IEmbeddingProvider Create(out StubProvider recorder, EmbeddingBatch? response = null)
    {
        recorder = new StubProvider { Response = response };
        return recorder;
    }
}
