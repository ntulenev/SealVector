using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using SealVector.Embeddings;

namespace SealVector.Tests;

internal static class TestHost
{
    internal static IHost Build() => Build(ProviderFactory.Create(out _));

    internal static IHost Build(IEmbeddingProvider provider)
    {
        var builder = Host.CreateApplicationBuilder();
        var services = builder.Services;
        services.AddSingleton(provider);
        services.AddSingleton<IEmbeddingDecoder, EmbeddingDecoder>();
        services.AddSingleton<IVectorDatabase, VectorDatabase>();
        services.AddSingleton<IVectorCatalog>(sp => (IVectorCatalog)sp.GetRequiredService<IVectorDatabase>());
        Playground.Hosting.Composition.RegisterOperations(services);
        return builder.Build();
    }
}
