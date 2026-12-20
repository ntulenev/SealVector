# Moving from SealVector 1.x to 2.0

Version 2.0 changes the fully qualified names of public .NET types. Rebuild applications and
libraries that consume SealVector. A type forward can change an assembly reference while
keeping the full type name. It cannot redirect a renamed namespace.

1. Update all SealVector references together. Keep the same package IDs and use matching versions.
2. Reference `SealVector` explicitly if you use the embedded database. Neither
   `SealVector.Client` nor `SealVector.Embeddings` brings it in transitively anymore.
3. Replace old imports with the namespaces below. Check global usings, aliases, DI registrations,
   assembly-qualified type strings and reflection lookups. Recompile dependent libraries too.
4. Run existing searches and load a saved snapshot. The HTTP routes and JSON, CLI options,
   configuration keys, replay files and snapshot format have not changed.

## Example

A 1.x application could import `SealVector` alone. In 2.0, use the collection facade and
the two model namespaces used in the example.

```csharp
using SealVector.Collections;
using SealVector.Models.Collections;
using SealVector.Models.Embeddings;

var teams = new VectorCollection(new CollectionSpec(new VectorSpace("sports", 2)));
teams.UpsertVector(new VectorRecord("mun", "Manchester United", [1, 0]));
Console.WriteLine(teams.SearchVector([1, 0], 1)[0].Text);
```

For HTTP calls, keep `using SealVector.Client;` for `VectorClient`. Add
`using SealVector.Transport.Wire;` for requests and `using SealVector.Transport.Results;`
when naming SDK results. For live embeddings keep `using SealVector.Embeddings;` for
`OpenAiProvider` and add `using SealVector.Embeddings.Hosting;` for DI extension methods.

## Public types that moved

| Previous namespace | New namespace | Types |
| --- | --- | --- |
| `Benchmarks` | `SealVector.Benchmarks` | `ScanBenchmarks` |
| `SealVector` | `SealVector.Abstractions.Analysis` | `ICollectionAnalysis`, `IInteractiveAnalysis` |
| `SealVector` | `SealVector.Abstractions.Collections` | `ICollectionService`, `IImportService`, `IIndexLookup`, `IRecordService`, `IVectorCatalog` |
| `SealVector` | `SealVector.Abstractions.Embeddings` | `IEmbeddingDirectory`, `IEmbeddingInfoService`, `IEmbeddingProvider` |
| `SealVector` | `SealVector.Abstractions.Search` | `ISearchService` |
| `SealVector` | `SealVector.Abstractions.Snapshots` | `ISnapshotStore` |
| `SealVector` | `SealVector.Collections` | `IVectorDatabase`, `VectorCollection`, `VectorDatabase` |
| `SealVector` | `SealVector.Logic.Analysis` | `CollectionAnalysis` |
| `SealVector` | `SealVector.Logic.Collections` | `CollectionService`, `ImportService`, `RecordService`, `VectorImport` |
| `SealVector` | `SealVector.Logic.Embeddings` | `EmbeddingInfoService` |
| `SealVector` | `SealVector.Logic.Search` | `SearchService` |
| `SealVector` | `SealVector.Models.Analysis` | `Comparison`, `MapPoint`, `Measurement`, `PackedIndex`, `Precision`, `Projection`, `QueryProjection` |
| `SealVector` | `SealVector.Models.Collections` | `CollectionName`, `CollectionSpec`, `CollectionSummary`, `RecordId`, `VectorIndex`, `VectorInput`, `VectorRecord` |
| `SealVector` | `SealVector.Models.Embeddings` | `EmbeddingAvailability`, `EmbeddingBatch`, `EmbeddingSource`, `VectorSpace` |
| `SealVector` | `SealVector.Models.Search` | `DistanceMetric`, `FlatIndex`, `Hit`, `HybridEvidence`, `HybridRanking`, `IndexType`, `ProbeCount`, `ResultLimit`, `SearchExplanation`, `SearchLimits`, `SearchResult`, `SearchWidth`, `SimdMath`, `VectorMath`, `VectorQuery` |
| `SealVector` | `SealVector.Persistence.Snapshots` | `FileSnapshotStore` |
| `SealVector` | `SealVector.Storage` | `SnapshotStore` |
| `SealVector.Build` | `SealVector.Rules` | `RulesAnalyzer` |
| `SealVector.Client` | `SealVector.Transport.Results` | `CollectionInfo`, `SearchResponse` |
| `SealVector.Client` | `SealVector.Transport.Wire` | `Document`, `EmbeddingInfo`, `SearchRequest` |
| `SealVector.Embeddings` | `SealVector.Embeddings.Hosting` | `EmbeddingServices` |
| `SealVector.Embeddings` | `SealVector.Embeddings.Protocol` | `EmbeddingDecoder`, `IEmbeddingDecoder` |
