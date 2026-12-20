using SealVector.Abstractions.Analysis;
using SealVector.Abstractions.Collections;
using SealVector.Abstractions.Embeddings;
using SealVector.Abstractions.Search;
using SealVector.Logic.Analysis;
using SealVector.Logic.Collections;
using SealVector.Logic.Embeddings;
using SealVector.Logic.Search;

namespace SealVector.Logic.Tests;

internal static class ServiceFactory
{
    internal static IInteractiveAnalysis Analysis(IIndexLookup lookup) => new CollectionAnalysis(lookup);

    internal static ISearchService Search(IIndexLookup lookup, IEmbeddingProvider provider) =>
        new SearchService(lookup, provider);

    internal static IImportService Import(IIndexLookup lookup, IEmbeddingProvider provider) =>
        new ImportService(lookup, provider);

    internal static IRecordService Records(IIndexLookup lookup) => new RecordService(lookup);

    internal static ICollectionService Collections(IVectorCatalog catalog) => new CollectionService(catalog);

    internal static IEmbeddingInfoService Info(IIndexLookup lookup, IEmbeddingDirectory directory) =>
        new EmbeddingInfoService(lookup, directory);
}
