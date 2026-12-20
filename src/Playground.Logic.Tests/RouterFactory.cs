using Playground.Abstractions.Fixtures;
using Playground.Logic.Embedding;

using SealVector.Abstractions.Embeddings;

namespace Playground.Logic.Tests;

internal static class RouterFactory
{
    internal static IEmbeddingProvider Create(IEmbeddingProvider local, ICapturedEmbeddings captures,
        IEmbeddingProvider hosted) => new SportsProvider(local, captures, hosted);
}
