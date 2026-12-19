using SealVector;
using SealVector.Embeddings;

namespace Playground.Hosting;

/// <summary>Composes the loopback playground and optional live provider.</summary>
internal static class Composition
{
    internal static bool Register(WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var configuration = builder.Configuration;
        const string LIVE = "EnableOpenAI";
        var enabled = configuration.GetValue<bool>(LIVE);
        services.AddKeyedSingleton<IEmbeddingProvider, TrigramProvider>(TrigramProvider.MODEL);
        if (enabled)
        {
            services.AddOpenAiAccess(configuration[OpenAiOptions.KEY]);
            services.AddEmbeddingTransport();
            services.AddKeyedSingleton<IEmbeddingProvider, OpenAiProvider>(CachedEmbeddings.RAW);
            services.AddKeyedSingleton<IEmbeddingProvider, CachedEmbeddings>(SportsProvider.HOSTED);
        }
        else
        {
            services.AddKeyedSingleton<IEmbeddingProvider, OfflineProvider>(SportsProvider.HOSTED);
        }
        services.AddSingleton<IEmbeddingProvider, SportsProvider>();
        services.AddSingleton<ICapturedEmbeddings, CapturedEmbeddings>();
        services.AddSingleton<ICatalogSeed, SportsSeed>();
        RegisterOperations(services);
        services.AddSingleton<IVectorCatalog>(sp =>
        {
            IVectorCatalog catalog = new VectorDatabase();
            sp.GetRequiredService<ICatalogSeed>().Populate(catalog);
            return catalog;
        });
        return enabled;
    }

    internal static void RegisterOperations(IServiceCollection services)
    {
        services.AddSingleton<IIndexLookup>(sp => sp.GetRequiredService<IVectorCatalog>());
        services.AddSingleton<IImportService, ImportService>();
        services.AddSingleton<ISearchService, SearchService>();
        services.AddSingleton<ICollectionAnalysis, CollectionAnalysis>();
    }
}
