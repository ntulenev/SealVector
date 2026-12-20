using Microsoft.Extensions.Options;

using Playground.Abstractions.Fixtures;
using Playground.Infrastructure.Embedding;
using Playground.Infrastructure.Fixtures;
using Playground.Models.Embedding;

using SealVector.Abstractions.Embeddings;

namespace Playground.Infrastructure.Tests;

internal static class ProviderFactory
{
    internal static ICapturedEmbeddings Fixtures() => new CapturedEmbeddings();

    internal static IEmbeddingProvider Local() => new TrigramProvider();

    internal static IEmbeddingProvider Offline() => new OfflineProvider();

    internal static IEmbeddingDirectory Directory(ICapturedEmbeddings fixtures, bool live) =>
        new EmbeddingDirectory(fixtures, Options.Create(new EmbeddingSettings(live)));
}
