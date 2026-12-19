using Microsoft.Extensions.Options;

using SealVector;

namespace Playground.Infrastructure.Tests;

internal static class ProviderFactory
{
    internal static ICapturedEmbeddings Fixtures() => new CapturedEmbeddings();

    internal static IEmbeddingProvider Router(ICapturedEmbeddings fixtures) =>
        new SportsProvider(new TrigramProvider(), fixtures, new OfflineProvider());

    internal static IEmbeddingDirectory Directory(ICapturedEmbeddings fixtures, bool live) =>
        new EmbeddingDirectory(fixtures, Options.Create(new EmbeddingSettings(live)));
}
