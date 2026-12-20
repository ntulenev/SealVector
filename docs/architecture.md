# Architecture

SealVector is an embedded .NET engine with two applications. The Playground hosts an in-memory
catalog over HTTP. Playground.Sports measures ranking and entity resolution against a labeled dataset.
Both can run offline. The engine can run in a third application without either host.

## Runtime architecture

Follow a search from the browser or a client. The host wires the services below in
[Composition](../src/Playground/Hosting/Composition.cs). The arrows show runtime calls.
The [dependency table](#dependency-map) lists compile-time references.

```mermaid
flowchart TD
    Browser[Sports portal] --> HTTP[Playground HTTP routes]
    SDK[Typed .NET client] --> HTTP
    HTTP --> Resolution[Team resolution]
    CLI[Playground.Sports CLI] --> Runner[Playground.Logic experiment runner] --> Rules[Shared identity rules]
    Resolution --> Rules
    Resolution --> Search[Measured search]
    HTTP --> Search
    Search --> Engine[Search service]
    Search -. Optional OTLP .-> Collector[Collector]
    HTTP --> Import[Import service]
    Import --> Provider{Embedding provider}
    Engine --> Provider
    Provider --> Local[Captured labels or local trigrams]
    Provider -->|Live enabled| API[OpenAI embeddings]
    HTTP --> Services[Collection, record, analysis and embedding info services]
    Services --> Catalog[In-memory catalog]
    Import --> Catalog
    Engine --> Catalog
    Embedded[Embedded .NET caller] --> Catalog
    Catalog --> Index[VectorIndex aggregate]
    Index --> Strategy[Flat, IVF or HNSW]
    Embedded -->|Explicit save or load| Store[Snapshot store]
    Store --> Disk[Generation files]
```

A record read starts in [RecordRoutes](../src/Playground.Routing/Routes/RecordRoutes.cs).
The route converts path and query text to a `CollectionName` and a `RecordId`.
[RecordService](../src/SealVector.Logic/Collections/RecordService.cs) implements `IRecordService`,
opens the collection through `IIndexLookup` and returns a domain record. The route builds a
`Document` for the HTTP client. A single record includes its vector. The list omits vectors.
The seed adapter reads its own file format. Snapshot layouts stay in persistence.

Every host owns its own catalog or study inputs. The Playground populates the catalog
from the sports replay on startup. The embedded caller controls when a snapshot is saved.
The [Compose diagram](compose.md) follows the optional telemetry path to Grafana.

## Incoming team resolution

```mermaid
sequenceDiagram
    actor Operator
    participant UI as Resolution tab
    participant R as TeamResolver
    participant S as Search service
    participant I as IdentityRules
    participant C as Chat reviewer
    Operator->>UI: Select a provider example
    UI->>R: POST /api/resolution
    R->>S: Hybrid search of teams
    S-->>R: Ranked hits with scores and metadata
    R->>I: Check all four attributes and identity
    I-->>R: Eligibility and unique match if present
    R-->>UI: Confirmation, conflicts and alternatives
    alt Confirmed alias or exact name
        UI-->>Operator: Inspect the confirmed team
    else Unresolved with eligible candidates
        opt Review enabled and requested
            Operator->>UI: Request AI review
            UI->>R: POST with review=true
            R->>S: Refresh candidates
            R->>I: Recheck identity
            opt Still unresolved with a compatible shortlist
                R->>C: Label, attributes and up to five eligible teams
                C-->>R: Proposed ID or abstention and usage
                R->>R: Reject IDs outside the shortlist
            end
            R-->>UI: Updated evidence and optional suggestion
        end
        Operator->>UI: Link or keep separate for this comparison
    else Incomplete or conflicting squad
        UI-->>Operator: Inspect missing or conflicting attributes
    end
```

The resolver passes the incoming spelling to search. Only the captured embedding adapter
looks up the bundled transliteration of Bayern München. Other providers receive the original label.
The [resolver](../src/SealVector.Resolution/Matching/TeamResolver.cs) considers at most
100 ranked teams. The [reviewer](../src/SealVector.Resolution/Adapters/ChatTeamReviewer.cs)
uses `gpt-4.1-mini` for explicitly requested reviews. It cannot change a catalog record.
The CLI evaluates the same rules against labeled data and keeps the answer key outside the prompt.

## Dependency map

In [Solution Explorer](../src/SealVector.slnx), `Library` groups the SealVector projects and
`Playground` groups the demo hosts, their adapters and tests. Each group is organized by responsibility.
The table uses short names for the
`SealVector.*` libraries. [ProjectBoundaryTests](../src/SealVector.Tests/Architecture/ProjectBoundaryTests.cs)
check project membership, package versions, allowed dependencies and compiled references.
Namespaces follow the project name and relative folder path. See the [2.0 migration guide](migration-2.md).

| Project | Direct project references | Owns |
| --- | --- | --- |
| Models | None | Collection aggregate, record identity, math, ranking policies and immutable inputs |
| Abstractions | Models | Typed catalog, search, import, provider, analysis and snapshot contracts |
| Logic | Models, Abstractions | Import, query execution and bounded analysis |
| Persistence | Models, Abstractions | File generations, manifests, binary cache codecs using System.IO.Abstractions |
| Transport | Models | Shared wire records, collection mapping and SDK results |
| SealVector | Models, Abstractions, Logic, Persistence | Embedded API, in-memory catalog and snapshot entry points |
| Client | Models, Transport | Typed HTTP operations |
| Embeddings | Models, Abstractions | OpenAI transport and indexed response decoding |
| Resolution.Contracts | Models | Identity rules, player, championship and team identities, resolution inputs, decisions and service interface |
| Resolution | Models, Abstractions, Embeddings, Resolution.Contracts | Team resolution, constrained review and chat adapter |
| Playground.Models | Models, Resolution.Contracts | Sports corpus, experiment values, embedding settings, translation validation and evaluation results |
| Playground.Abstractions | Playground.Models, Models, Abstractions, Resolution.Contracts | Replay lookup, catalog seed, store, runner and reporting contracts |
| Playground.Logic | Playground.Models, Playground.Abstractions, Models, Abstractions, Resolution.Contracts | Experiment orchestration, evaluation, ranking studies, review reporting, embedding selection and catalog initialization |
| Playground.Routing | Models, Abstractions, Transport, Resolution.Contracts | HTTP endpoints and payload mapping |
| Playground.Infrastructure | Playground.Models, Playground.Abstractions, Models, Abstractions, Embeddings, Resolution.Contracts | Corpus files, replay storage, seed data and provider adapters |
| Playground | Playground.Logic, Playground.Models, Playground.Abstractions, SealVector, Models, Abstractions, Logic, Playground.Routing, Playground.Infrastructure, Embeddings, Resolution, Resolution.Contracts | Web composition, telemetry and UI |
| Playground.Sports | Playground.Infrastructure, Playground.Logic, Playground.Models, Playground.Abstractions, Models, Abstractions, Embeddings, Resolution, Resolution.Contracts | CLI arguments, composition and text reporting |
| SealVector.Benchmarks | Models | BenchmarkDotNet harness |
| SealVector.Rules | None | Private compiler analyzer attached through shared build targets |
| SealVector.Tests | Runtime projects | Facade, integration, architecture and cross-project tests |
| SealVector.Rules.Tests | Rules, Logic, Transport, Embeddings, Resolution.Contracts | Compile examples against actual contracts and inspect Roslyn diagnostics |
| Other `*.Tests` | Matching production project | Focused unit tests for the owning assembly |

The HTTP SDK and OpenAI adapter can each be installed independently of the embedded database.

### HTTP and SDK compatibility

The HTTP client and server exchange the records in [Wire](../src/SealVector.Transport/Wire).
Only the server uses [Playground-specific payloads](../src/Playground.Routing/Transport).
`CollectionMapping` converts collection settings in either direction. Search responses carry
primitive fields and nested wire records. The SDK maps them to immutable metadata and query
coordinates after deserialization. JSON attributes belong on transport types.

[CollectionInfo and SearchResponse](../src/SealVector.Transport/Results) use the namespace
`SealVector.Transport.Results` and keep their constructors and domain-valued properties.
They are client results and never used as HTTP payloads. Direct JSON serialization of a domain
`Hit` now follows the caller's null handling settings. The HTTP API still omits absent hybrid scores.

## Aggregate and identity boundaries

[VectorIndex](../src/SealVector.Models/Collections/VectorIndex.cs) is the aggregate root for one
collection. It validates the schema at creation, checks incoming records against the metric and
width, and changes records and derived indexes under the same lock. `VectorRecord` has an ordinal
`RecordId` and immutable coordinates and metadata. Replacing a record leaves older snapshots valid.
Indexes and adjacency lists stay private to the aggregate. The persistence assembly has internal
access for restoring derived state on a new, unpublished index. The test assembly also has
internal access to check that an index rejects incompatible exports before replacing its
current search state. These checks complement the on-disk recovery tests because the binary
reader validates sizes and degrees before the model sees the cache.

The [catalog](../src/SealVector/Collections/VectorDatabase.cs) owns the lifetime of named indexes.
`IVectorCatalog` allows creation, listing and removal. `IIndexLookup` grants lookup of an existing
index, including its record operations. The Playground shares one catalog across those interfaces.
A catalog listing captures the names and definitions directly, avoiding a second lookup after a
concurrent removal. The embedded string-based API translates keys at entry. The typed path carries
`CollectionName` and `RecordId` into the domain.

```csharp
using SealVector.Abstractions.Collections;
using SealVector.Collections;
using SealVector.Models.Collections;
using SealVector.Models.Embeddings;

IVectorCatalog catalog = new VectorDatabase();
var name = new CollectionName("teams");
var teams = catalog.Create(name, new CollectionSpec(new VectorSpace("sports", 2)));
var key = new RecordId("mun");
var input = new VectorInput(key, "Manchester United", vector: [1, 0]);
teams.UpsertVector(input.Materialize());
var saved = teams.Snapshot();
teams.Delete(key);
Console.WriteLine(saved.Single().Text); // Manchester United
```

### Playground domain

The web host and sports CLI share the vector engine. The two shared Playground projects sit under
`Playground/Domain` in Solution Explorer. [Playground.Models](../src/Playground.Models) references
only the library's domain values and shared sports contracts. [Playground.Abstractions](../src/Playground.Abstractions)
defines the interfaces used to connect the hosts to those values.

```mermaid
flowchart LR
    Web[Playground web host] --> Seed[ICatalogSeed]
    Web --> Router[IEmbeddingProvider]
    Seed --> Source[ISeedSource]
    Seed --> Replay[ICapturedEmbeddings]
    Router --> Replay
    Router --> Local[Local trigrams]
    Router --> Hosted[Cached live provider or offline refusal]
    CLI[Playground.Sports] --> Runner[IExperimentRunner]
    Runner --> Store[ISportsStore]
    Runner --> Evaluation[IExperimentEvaluation]
    Runner --> Study[IExperimentStudy]
    Runner --> Review[IReviewEvaluation]
    Review --> Policy[ITeamReviewPolicy]
    Evaluation --> Output[IExperimentReport]
    Study --> Output
    Review --> Output
```

The arrows show runtime calls through interfaces. The application project references only models,
contracts and the options package. Both hosts choose the implementations during composition.
[Composition tests](../src/SealVector.Tests/Architecture/CompositionTests.cs) check the owning assembly,
registration by interface, optional providers and per-host lifetimes. The build rejects direct adapter
dependencies in Logic even if they appear only in a parameter or a nested generic argument.

* The web host registers `ICatalogSeed` in Logic. It reads immutable inputs through `ISeedSource`
  and resolves all three collections through `ICapturedEmbeddings` before writing any records.
  Required seed labels must have vectors. An optional lookup allows new search labels to use a live provider.
* The CLI parses switches into an `ExperimentPlan` and invokes `IExperimentRunner`.
  [Playground.Logic](../src/Playground.Logic) runs studies and evaluations without referencing either host,
  the storage implementation or the OpenAI adapter. Both hosts share the same `ITeamReviewPolicy` for
  confirming candidates and validating optional AI suggestions.
  The runner loads batches through `ISportsStore`. An immutable `ExperimentSample` pairs each labeled
  example with a snapshot of its query vector and the candidate teams. The runner delegates ranking
  to `IExperimentEvaluation`, index and translation comparisons to `IExperimentStudy` and optional review
  to `IReviewEvaluation`. Each service sends results through `IExperimentReport`.
  The storage adapter owns file formats. The report adapter owns console formatting.
* Team, player and championship identities belong to `SealVector.Resolution.Contracts`.
  This lets the demo verify references without depending on the matching implementation.

[SportsData](../src/Playground.Infrastructure/Storage/SportsData.cs) checks the three canonical sections
and their document identities for both hosts. The web seed accepts rows without evaluation queries.
[CorpusFile](../src/Playground.Infrastructure/Storage/CorpusFile.cs) additionally requires query labels
and roster metadata. It resolves a player's team name to exactly one
`TeamId` when reading the original JSON. [Corpus](../src/Playground.Models/Roster/Corpus.cs) checks uniqueness,
complete canonical squads and references. Players, teams and championships have distinct keys.
An incomplete incoming `Squad` can still be ranked but cannot confirm a match. Only a
`TeamLabel` enters matching or chat review. The expected `TeamId` stays in the evaluation case.

### When a primitive carries domain meaning

Use a distinct type when two valid values can be swapped, a rule must hold across callers
or the value owns behavior. Keep the conversions at the boundary.

| Boundary | Decision |
| --- | --- |
| Search | `ResultLimit`, `ProbeCount` and `SearchWidth` have independent positive ranges. `SearchLimits` widens the hybrid shortlist without changing the requested result count. HNSW expands a narrow frontier to fit the result limit. |
| Index settings | `CollectionSpec` owns the relationship between graph degree and construction width. Numeric settings remain compatible with existing constructors, JSON and snapshots. Each index validates the spec and stores typed search defaults. |
| Matching | `NormalizedName` compares labels without changing their display spelling. A key with no letters or digits cannot confirm a match. Alias entries pair a team key with a normalized target name. |
| Sports attributes | Player position, competition format and the four squad attributes have separate types. Blank optional fields become unknown. Required fields reject blank labels. Exact ordinal comparison preserves feed semantics. |
| Replay and review | `TranslationCount` checks the expected batch size. `ReviewUsage` accumulates prompt and completion tokens independently with checked arithmetic. The provider answer stays untrusted text until shortlist validation. |
| Evaluation | `DecisionTotals` and `RankingTotals` require one result per case. Only known teams contribute to ranking accuracy. |
| Other primitives | Keep transport fields, configuration keys, file paths, text to embed, arbitrary metadata, coordinates, loop counters and raw measurements in their native forms. Validate them at their owning boundary. |

Existing callers can use `SearchVector` or construct a numeric `VectorQuery` and reuse its
`GetLimits()` result. For a typed search, supply the IVF and graph settings by name.

```csharp
var limits = new SearchLimits(new ResultLimit(5),
    probes: new ProbeCount(2), width: new SearchWidth(32));
Hit[] clubs = index.Search(queryVector, limits);
```

## Dependency injection and service lifetimes

The two composition roots share [credential validation and HTTP registration](../src/SealVector.Embeddings/Hosting/EmbeddingServices.cs).
Only a host reads raw configuration. A live mode requires validated `IOptions<OpenAiOptions>` at startup.
Application services receive their dependencies through interfaces. A keyed provider is selected by
the web host. The router sees the captured data through `ICapturedEmbeddings`. Only the catalog factory
uses `ICatalogSeed` to populate an empty catalog.

| Owner | Lifetime | Registration and purpose |
| --- | --- | --- |
| [Playground](../src/Playground/Hosting/Composition.cs) | Singleton per host | `IVectorCatalog` and `IIndexLookup` resolve to the same catalog. Each host owns an independent immutable replay. |
| Playground | Singleton per host | Search, import and analysis keep operation state in local variables. Providers use the same host's replay. |
| Playground | Singleton per host | `ITeamResolution` uses the measured search service. Only `--EnableReview=true` registers a reviewer. |
| [Playground.Sports](../src/Playground.Sports/Hosting/Composition.cs) | Singleton per host | `ISportsStore` owns the paths. `--live` or `--refresh-extra` enables an embedding provider. Only `--review` enables chat. |
| Playground.Sports | Transient | Each `IExperimentRunner` receives the store and the enabled provider capabilities at construction. An incompatible plan fails before reading the corpus. |

In a replay-only Playground.Sports run, the container holds no live embedding client or chat reviewer.
[MeasuredSearch](../src/Playground/Hosting/MeasuredSearch.cs) wraps the keyed
`ISearchService` in the host. The engine returns measurements and cache provenance
as values. Only the Playground depends on OpenTelemetry hosting and OTLP export.
Structured search logs contain durations, hit and token counts, mode and cache status.
A host can export the `SealVector.Playground` source and meter with `--EnableTelemetry=true`.
Trace and metric export are disabled by default. Configure a trusted collector with
`OTEL_EXPORTER_OTLP_ENDPOINT`. Use the collector's gRPC endpoint with the default protocol.

| Signal | Measurement |
| --- | --- |
| `sealvector.search` | One span per search with mode and cache hit on success |
| `sealvector.embedding.duration`, `sealvector.ranking.duration` | Histograms in milliseconds |
| `sealvector.search.completed` | Searches by mode and cache hit |
| `sealvector.search.failed`, `sealvector.search.canceled` | Failures and caller cancellations by mode |
| `sealvector.search.input_tokens` | Provider input tokens consumed by successful searches |

The Playground binds its hosted fallback to an offline refusal unless explicitly enabled.
[CompositionTests](../src/SealVector.Tests/Architecture/CompositionTests.cs) start isolated hosts,
resolve each mode and test invalid credentials without sending network requests. The operation tests
reuse the web application's service registrations with a recording provider and an empty catalog.

## How a team reaches the index

1. [RecordRoutes](../src/Playground.Routing/Routes/RecordRoutes.cs) converts each wire document to
   a `VectorInput`. The route validates the collection name. Record IDs compare ordinally.
   The input takes a snapshot of coordinates and metadata before the first asynchronous call.
2. [VectorImport](../src/SealVector.Logic/Collections/VectorImport.cs) validates the full batch against
   the collection's space and metric. Only rows without coordinates require embedding.
3. [SportsProvider](../src/Playground.Logic/Embedding/SportsProvider.cs) routes local trigrams separately.
   For a hosted model, it copies captured vectors, requests just the missing labels and places each
   answer back at the original position. Offline mode refuses misses. The HTTP adapter freezes
   the submitted labels before serialization and uses that snapshot to validate the response size.
   The decoder checks provider positions, vector count, width and finite values.
   [CachedEmbeddings](../src/Playground.Infrastructure/Embedding/CachedEmbeddings.cs) takes an
   immutable copy of each provider vector before caching it. Every result gets independent buffers,
   even for duplicate labels in a single request.
4. The collection validates the assembled records before acquiring its write lock. No provider
   call holds the lock. The last write for a duplicate ID wins. A rejected request or malformed
   embedding batch leaves the collection unchanged.

For example, import a captured `Man Utd`, a new team label and a player with explicit coordinates.
Only the new label needs the hosted provider. An invalid player vector rejects the entire import
before that request. [ImportTests](../src/SealVector.Tests/Playground/ImportTests.cs) exercise these cases.

[SearchService](../src/SealVector.Logic/Search/SearchService.cs) accepts a validated query and separates
embedding time from index time. Explicit vector searches bypass embedding. The HTTP boundary maps
the result back to a wire record. Compare IVF and HNSW against the exact flat scan with the same
metric and filter. HNSW keeps tombstones traversable until rebuild. Adjacency spans are valid only
until the next mutation of their layer.

## Storage and replay

[FileSnapshotStore](../src/SealVector.Persistence/Snapshots/FileSnapshotStore.cs) implements
`ISnapshotStore` and publishes the manifest last. [IndexCache](../src/SealVector.Persistence/Snapshots/IndexCache.cs)
converts graph layers and inverted lists to the original binary format. Indexes receive typed
state and validate graph topology or partition membership before accepting it. The original
`SnapshotStore.Save` and `Load` methods delegate to this adapter.
See [the API guide](api.md) for the file format and recovery limits.

The runner passes a vector space, public labels and an embedding batch to
[ISportsStore](../src/Playground.Abstractions/Experiments/ISportsStore.cs).
[SportsStore](../src/Playground.Infrastructure/Storage/SportsStore.cs) owns the replay file representation
and snapshots labels and coordinates before writing. A local cache takes precedence over bundled compressed
fixtures. A mismatched cache fails explicitly. Reads verify the model, width, ordered labels and
batch shape. Translated labels stay private, so the extra replay checks their count and dimensions.
Refresh it when translations change. A temporary file protects the previous cache during writes.

For `--study --refresh-extra`, `TeamTranslations` checks for one nonblank translation per team before
submitting any labels, even when `--live` also refreshes the base roster. The translations
go to the embedding provider along with the context labels. Only the context labels and the
resulting vectors and token count go into the extra replay.

The [host](../src/Playground.Sports/Hosting/Composition.cs) supplies typed vector spaces and
registers [TextExperimentReport](../src/Playground.Sports/Reporting/TextExperimentReport.cs).
The workflow reports rankings and measurements through `IExperimentReport`.
Only the host selects OpenAI models and the text output destination.
Comparison mode evaluates all four spaces. Index experiments, translation tests
and chat review run only on the primary 256-dimensional space. Playground.Sports measures `VectorIndex`
directly so it needs no dependency on the embedded catalog facade.

Sports experiments require at least one query before any embeddings are requested.
Labels without letters or digits provide no lexical evidence and bypass chat review.
[Review](../src/SealVector.Resolution/Matching/Review.cs) first applies deterministic identity rules. Its single-case
decision takes a source label and ranked hits without the evaluation key. It offers
the first five compatible candidates to `ITeamReviewer` for unresolved cases. The chat
adapter serializes the incoming label, attributes and candidate IDs and names. The expected ID
stays with evaluation. An unknown ID or abstention leaves the case unresolved. Token usage still
counts when a reviewer abstains or returns an invalid ID.

## Ranking and comparison

Flat and packed scans use the same `Neighbor` ordering and `TopK` heap. The heap prefers larger
scores and breaks ties by ordinal record ID. It negates Euclidean distance internally and
restores positive distances when producing hits. The comparison builds every variant from
the same validated snapshot. Repeated IDs contribute only their final record to recall and
payload size, including after the HNSW delete and reinsert pass.

## Roslyn diagnostics

The test project alone references the Coverlet collector. It instruments the application assemblies
for the [coverage report](api.md#verification) and stays out of runtime packages.

[SealVector.Rules](../src/SealVector.Rules) targets .NET Standard 2.0. A bootstrap build checks the analyzer itself.
[Directory.Build.targets](../src/Directory.Build.targets) exposes project properties to Roslyn,
including the exact composition type and test flag. Diagnostics are errors. Generated code is
excluded. Compiler XML checks complement the handwritten declaration rules.

| ID | What the build checks |
| --- | --- |
| SV001 | Document all handwritten types and all declared public and internal members outside tests |
| SV002 | Each parameter documented once by its actual name |
| SV003 | Align XML comments, respect the configured width and isolate every opening and closing tag |
| SV004 | Raw settings confined to host composition, required options and startup validation |
| SV005 | Required, guarded loggers and no null logger implementations |
| SV006 | Fields and constants after properties, constructors and methods |
| SV007 | Named numeric and character limits, configuration keys, delays and test deadlines |
| SV008 | One handwritten type per source file, including nested types |
| SV009 | Interface-based service registration and resolution |
| SV010 | Configured C# line width, including tests |
| SV011 | Async suffix on task, value task and async stream operations |
| SV012 | Guard required dependencies and public arguments before use |
| SV013 | Inject the service contract in constructors |
| SV014 | Narrow mutable contracts and prevent array storage in workflow and adapter services |
| SV015 | Name repeated JSON fields and shared protocol values |
| SV016 | Allow partial types with a generated companion |
| SV017 | Construct registered services in composition or factories, including the sports replay store in tests |
| SV018 | Isolate I/O and binary codecs and reject JSON serialization attributes in domain assemblies, including Playground.Models and Playground.Abstractions |
| SV019 | Name application diagnostic codes |
| SV020 | Isolate infrastructure, DI, storage records, console output and provider options from workflows, including signatures and generic arguments in Playground.Logic |
| SV021 | Cancel a supported asynchronous text read directly |
| SV022 | Restrict routes to approved application ports and keep index and ranking implementations out |
| SV023 | Use wire payloads in the HTTP SDK's generic JSON calls |
| SV024 | Require exactly one Unit, Integration or Architecture category per xUnit fact or theory |

SV022 checks the referenced symbols, including aliases. A new interface in Abstractions has
no route access until it is approved. [RoutingBoundaryTests](../src/SealVector.Tests/Architecture/RoutingBoundaryTests.cs)
also starts the web host and inspects the actual API handlers. This catches handlers registered
outside the routing project. [ProjectBoundaryTests](../src/SealVector.Tests/Architecture/ProjectBoundaryTests.cs)
checks server and shared payload properties, including array elements and generic arguments.

The sports runner may reference experiment interfaces and domain values. The host chooses
the concrete adapters. Keep replay records in Storage, rendering in Reporting and provider
configuration in Hosting. The compiler checks the workflow folders against those boundaries.

SV009 and SV017 inspect generic registrations and non-generic `ServiceDescriptor` factories.
When a constructor reassigns a local before registration, the rules follow the value reaching
that call. The same analysis protects against returning a mutable collection through a local alias.

SV014 keeps the published array signatures for `IVectorDatabase.Names()`, `EmbeddingBatch.Vectors`,
`Measurement.Lists`, `Document.Vector`, `SearchRequest.Vector` and `SearchResponse.Hits`.
Treat these as caller-owned buffers. Snapshot the contents before retaining them.
For example, the hosted cache stores immutable coordinates by space and label. SV014 checks
service fields and properties for arrays, including nested dictionary value types.
For new contracts prefer read-only inputs and immutable saved values.

Tests are exempt from XML and ordinary literal rules. They retain checks such as logger safety,
async naming, member order, line width and named deadlines. The
[probe script](../build/verify-rules.ps1) compiles temporary good and bad inputs with the actual
project imports and checks the diagnostic IDs. Run it separately from other builds in the same
checkout. See [verification](api.md#verification) for the full sequence.

### XML documentation layout

SV001 checks declared accessibility even inside internal or private nested types. For example,
[EmbeddingRequest](../src/SealVector.Embeddings/Protocol/EmbeddingRequest.cs) documents the internal
constructor and every public property. Include interface members, events, fields, constants,
indexers, enum values and operators. Document positional record parameters on the type. Use
`<inheritdoc/>` only for an inherited contract. Test projects can omit documentation.

The [Visual Studio template](https://learn.microsoft.com/en-us/visualstudio/ide/reference/generate-xml-documentation-comments?view=visualstudio)
splits a summary across lines and shows short parameters and returns inline.
SealVector applies the expanded layout to **every paired element**, including nested tags.
SV003 requires the opening tag and closing tag each to occupy a line of their own.
Align each `///` with the declaration and stay within the 120-character limit.
Self-closing references such as `<paramref/>` can appear in the text.

```csharp
/// <summary>
/// Finds a team by its provider label.
/// </summary>
/// <param name="label">
/// The incoming team name.
/// </param>
/// <returns>
/// The team matching <paramref name="label"/> or null if the name is ambiguous.
/// </returns>
Team? Find(string label);
```

Use `/// <inheritdoc/>` for inherited contracts. The
[documentation analyzer](../src/SealVector.Rules/DocumentationRules.cs) checks layout independently of
whether the declaration requires a summary. This includes properties, fields and events.
