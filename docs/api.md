# Embedded, HTTP and storage reference

## Collections

A collection fixes its model, dimension, metric and index. Use names matching
`[a-z][a-z0-9_-]{0,63}`. Record keys are ordinal, case-sensitive, nonblank strings.
Upserts replace the entire record. Imports validate all vectors before committing.
The final occurrence of a duplicate ID wins. Reads return immutable documents.
Each collection locks mutations and candidate selection. Flat searches reuse a frozen snapshot until
a write invalidates it. IVF searches retain their partitions and HNSW captures matching records before
releasing the lock. Embedding and final ranking run outside the lock. Interactive analysis checks
the 2,000-record limit under the same lock before allocating its snapshot.
Dropping a collection closes its existing handles to writes. An in-flight import that loses
its collection fails with a conflict, even if a new collection now has the same name.
Previously acquired handles can still read the detached data.

```csharp
using SealVector.Collections;
using SealVector.Models.Collections;
using SealVector.Models.Embeddings;
using SealVector.Models.Search;

var spec = new CollectionSpec(new VectorSpace("text-embedding-3-small", 256),
    DistanceMetric.Cosine, IndexType.Ivf, Clusters: 8, NProbe: 2);
var teams = new VectorCollection(spec);
```

For text pass an `IEmbeddingProvider` to `UpsertAsync(provider, id, text, metadata)`
or `SearchAsync(provider, query, topK, filter)`. A batch returns ordered vectors
and token usage. A custom provider can run entirely offline. For an OpenAI example see
[composition](../src/Playground.Sports/Hosting/Composition.cs) and [the runner](../src/Playground.Sports/Experiments/ExperimentRunner.cs).
Use raw vector operations without provider registration. Store raw vectors from the
same embedding space as the collection.

### Mixed imports in 1.1

Use `UpsertBatchAsync` when some teams already have coordinates. In this example `provider` implements
`IEmbeddingProvider`, and `united` is a 256-dimensional vector from the collection's model.

```csharp
VectorInput[] clubs =
[
    new(new RecordId("mun"), "Manchester United", vector: united),
    new(new RecordId("lee"), "Leeds United")
];
int inputTokens = await teams.UpsertBatchAsync(provider, clubs);
```

Only Leeds United needs embedding. An invalid supplied vector rejects the batch before a provider
call. The SDK and embedded lookup and delete operations now reject invalid collection names and
blank record IDs with an argument error. A well-formed key that is absent retains its usual
missing-record behavior.

## Local HTTP server

Run `dotnet run --project src/Playground -- --urls http://127.0.0.1:5274`.
Every path below starts with `/api/collections`. Send JSON using camelCase.

| Method | Path | Operation |
| --- | --- | --- |
| GET | `/` | List names, settings and counts |
| PUT | `/{name}` | Create from a collection definition |
| DELETE | `/{name}` | Drop from memory |
| POST | `/{name}/records` | Upsert a document array, returning billed token count |
| GET | `/{name}/records` | List documents without vector payloads |
| GET | `/{name}/embedding` | Return `openAiEnabled` and `hasReplay` for the collection's model and dimensions |
| GET | `/{name}/record?id=mun` | Retrieve one document including coordinates |
| DELETE | `/{name}/record?id=mun` | Remove one document |
| POST | `/{name}/search` | Search by text or vector |
| GET | `/{name}/projection` | Two-dimensional PCA points |
| GET | `/{name}/benchmarks` | Local comparison for the selected collection |

A typical definition follows. Metrics are 0 cosine, 1 dot product and 2 Euclidean.
Indexes are 0 Flat, 1 IVF and 2 HNSW. The host allows widths through 8,192.
Interactive analysis accepts 1–2,000 documents.

```json
{
  "space": { "model": "local-trigrams", "dimensions": 256 },
  "metric": 0, "index": 2, "clusters": 8, "nProbe": 2,
  "m": 12, "efConstruction": 64, "efSearch": 32
}
```

The `custom` model accepts explicit vectors. Import JSON with rows like
`{"id":"mun","text":"Manchester United","vector":[1,0],"metadata":{"age":"Senior"}}`
into a two-dimensional collection. CSV requires id and text. Other columns are
metadata strings. CSV imports need a text provider. An existing row with the same
identifier is replaced. Enter a JSON array in the query field for vector search.

```sh
curl -s http://127.0.0.1:5274/api/collections/teams/search \
  -H 'Content-Type: application/json' \
  -d '{"text":"Man Utd","topK":5,"filter":{"gender":"Men","age":"Senior"}}'
```

Supply exactly one of `text` or `vector`. Optional `probes` and `efSearch` override
the collection defaults. IVF counts only populated partitions toward the probe budget.
Identical vectors can leave some trained partitions empty. Filters require all specified
key-value pairs to match.
For a worked calculation, add `"explain": true` to the search request. The optional
`explanation` contains the exact `query` coordinates, `vectorMs` and `hybridMs`.
The last two add up to `searchMs`. The client can POST the coordinates as a JSON
array to `/{name}/projection` for a temporary PCA map of the query and stored
records. The response separates `query` from `points` even if a stored ID is
literally "query". The map uses the same collection size limits as GET.
The benchmark skips Packed · Half if conversion would overflow or round a cosine vector to zero.
All other strategies still run. Direct construction of an unsupported packed index fails validation.
Keep explanations off when clients should not receive embedding coordinates.

The response includes `hits`, `embeddingMs`, `searchMs` and `tokens`.
From v1.17 the host also reports `source` as `Supplied`, `Local`, `Replay`, `Cache`, `OpenAI`
or `Unspecified`. The SDK exposes `SearchResponse.Source` and reads older responses as
`Unspecified`. Token counts alone cannot identify a replay.
A live embedding reused from this host's memory adds `"cacheHit": true`. A captured
replay or zero-token provider response alone does not set this flag.
Add `"hybrid": true` to a text query with at most 100 results to rerank a filtered
vector shortlist of up to `max(50, topK)` records. Each hit retains its raw `score`
and adds `hybrid.vector`, `hybrid.lexical` and `hybrid.combined` in the range [0, 1].
The last value determines rank, with ties sorted by ordinal ID. See the
[scoring example](../README.md#hybrid-ranking-and-identity-checks).
Missing attributes fail a filter. A hit includes ID, source text, metadata and raw score.
Bad requests return 400, missing records 404, conflicts 409 and provider failures 502.
The live server can send text to OpenAI and charge the configured account.
Keep it bound to loopback. The server does not implement authentication or quotas.

### Resolve a team

`POST /api/resolution` with `Content-Type: application/json` accepts this offline example.

```json
{"text":"Man Utd","squad":{"sport":"Football","country":"England","age":"Senior","gender":"Men"}}
```

The seeded catalog returns `confirmed` equal to `mun`. Each of up to 100 hybrid hits in
`candidates` carries a score breakdown, eligibility and conflicting attribute keys.
Confirmation requires a complete matching squad and a unique matching name or registered
alias among the retrieved teams. Missing attributes prevent a link. The operation never
modifies the catalog. The München example uses the stored Muenchen vector.

`?review=true` requests a paid second opinion for unresolved labels. It returns 409
unless the host started with `--EnableReview=true` and an API key. Only the first five
eligible hits are offered. Check `reviewed`, `suggested`, `inputTokens` and `outputTokens`
separately from embedding `tokens`. An abstention or an ID outside the shortlist gives
a null suggestion. A suggestion never changes `confirmed`.

## Typed SDK

```csharp
using SealVector.Client;
using SealVector.Models.Collections;
using SealVector.Models.Embeddings;
using SealVector.Transport.Wire;

using var http = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:5274/") };
var client = new VectorClient(http);
await client.CreateAsync("clubs", new CollectionSpec(new VectorSpace("custom", 2)));
await client.UpsertAsync("clubs", [new Document("mun", "Manchester United", Vector: [1, 0])]);
var response = await client.SearchAsync("clubs", new SearchRequest(Vector: [1, 0]));
Console.WriteLine(response.Hits[0].Text);
await client.DeleteAsync("clubs", "mun");
await client.DropAsync("clubs");
```

## Snapshot format v1

`SnapshotStore.SaveTo` and `LoadFrom` accept an `ISnapshotStore` and a typed `CollectionName`.
Persistence and sports replay adapters use System.IO.Abstractions to run the same stream codecs
against in-memory files in unit tests. Integration tests exercise actual directory and file operations.

Call `SnapshotStore.Save(root, name, collection)` and `SnapshotStore.Load(root, name)`
from embedded code. Use a trusted writable root. The root contains one folder per collection.
The manifest `collection.json` stores format version, complete settings, count and a generation GUID.
All data files live in the generation folder. A save closes the files before replacing the
manifest. Obsolete generations are retained. The API offers no automatic cleanup or write-ahead log.
Stores in one process serialize only manifest reads and replacements. Separate processes must
coordinate access to the same snapshot directory, especially on Windows.

| File | Encoding |
| --- | --- |
| `vectors.bin` | Little-endian UInt32 magic 0x31564553, Int32 version, width and row count, then row-major IEEE Float32 |
| `metadata.jsonl` | UTF-8, one JSON object per vector with position, key, label and attributes |
| `index.bin` | Optional derived cache, starting with the 16 generation bytes in .NET GUID order |

The IVF cache stores every centroid followed by its list length and zero-based row indices.
The graph cache stores levels in row order followed by adjacency counts and neighbor indices
for each row and layer. Counts, levels and indices are Int32. A missing or truncated cache can
be rebuilt. Snapshots compact deleted vertices by constructing a fresh graph. An approximate
ranking may therefore change after loading a graph that previously contained tombstones.
The vector file and labels are authoritative. Structural checks detect inconsistent headers,
lengths and row positions. Required fields include the first row's explicit position of zero.
Malformed authoritative data raises `InvalidDataException`. A missing data file still raises
an I/O error. Duplicate neighbors or an isolated base vertex in a multi-row graph trigger a
rebuild from the saved vectors. There is no checksum for arbitrary byte corruption.

## Packages

```sh
dotnet pack src/SealVector.Models -c Release -o artifacts/packages
dotnet pack src/SealVector.Abstractions -c Release -o artifacts/packages
dotnet pack src/SealVector.Logic -c Release -o artifacts/packages
dotnet pack src/SealVector.Persistence -c Release -o artifacts/packages
dotnet pack src/SealVector -c Release -o artifacts/packages
dotnet pack src/SealVector.Transport -c Release -o artifacts/packages
dotnet pack src/SealVector.Client -c Release -o artifacts/packages
dotnet pack src/SealVector.Embeddings -c Release -o artifacts/packages
```

Use the output directory as a local NuGet source alongside nuget.org. Keep all eight packages at
the same version. Installing `SealVector` brings Models, Abstractions, Logic and Persistence.
The SDK adds Transport. The optional OpenAI adapter is `SealVector.Embeddings`. Roslyn remains
a private build dependency. See the [dependency map](architecture.md#dependency-map) for details.

Version 2 changes .NET namespaces. [Update imports and rebuild](migration-2.md) when upgrading from 1.x.
The HTTP payloads and version 1 snapshot format remain unchanged.

## Verification

```sh
dotnet build src -c Release
pwsh -File build/unit-coverage.ps1
pwsh -File build/measure-coverage.ps1
pwsh -File build/coverage.ps1 -MinimumBranchCoverage 100
pwsh -File build/verify-performance.ps1
dotnet format src/SealVector.slnx whitespace --verify-no-changes --no-restore
dotnet run -c Release --no-build --project src/Playground.Sports -- --compare --study
pwsh -File build/verify-rules.ps1
pwsh -File build/verify-publish.ps1
cd tests
npm ci
npx playwright install chromium
npm test
```

Every production project has a matching `*.Tests` project. To work on one project, run
`dotnet test src/SealVector.Models.Tests`, for example. Run `dotnet test src` to include all suites.

`unit-coverage.ps1` selects only the Unit category. SV024 rejects missing or conflicting categories. It merges Coverlet hits
from the unit test processes and requires **at least 90% of lines and 90% of branches in each
production assembly**, including the Roslyn rules and benchmarks. A missing report fails the check.
Assemblies without conditional branches show `n/a` in that column. The report under
`artifacts/unit/<run>/` includes method counts and lists of uncovered lines, branches and methods.
A method hit means that at least one instrumented line ran. An unvisited method fails CI.
The two process entry points remain in all counts and run in the runtime suite, where every
executable line must be covered. Interfaces without executable code
have no coverage points. Exercise their behavior through implementations and consumers.

The separate runtime check in `measure-coverage.ps1` restores the local Coverlet tool and runs
`SealVector.Tests`, including integration and architecture checks. It reruns the
flat and SIMD arithmetic tests in a process with hardware intrinsics disabled. Both runs use
the same Release assemblies. Coverlet merges the hits using the native coverage file.
CI uploads the default and combined Cobertura reports under `artifacts/coverage`. The summary
reads the newest report. The build requires 100% combined branch coverage overall,
calculated from the covered and total branch counts before rounding. Run the script without
`-MinimumBranchCoverage` to print the report alone. Browser tests, analyzer probes and the standalone benchmark
run separately and contribute no hits to these percentages.
The [coverage review](coverage.md) explains the eight final branches and how to reproduce the measurements.

The [performance check](reliability.md#search-regression-checks) runs two offline studies.
A separate CI job starts [the Compose stack](compose.md), checks the search dashboard and
trace export, then removes the job's containers and volumes.

Playwright starts the app and refreshes the screenshots under docs. The publish check accepts
`-Live` to test an uncached name with a configured API key. The rules script also accepts
`-MSBuild` followed by the full Visual Studio MSBuild executable path.

The analyzer targets netstandard2.0. Shared targets add it after evaluating `IsTestProject`.
A bootstrap compilation lets the project analyze itself. Tests retain the dependency,
ordering and single-type rules. They allow undocumented declarations and literal test data.
Keep raw configuration in `Hosting/Composition.cs`. Validate options on startup. See
[the architecture guide](architecture.md#roslyn-diagnostics) for all rule IDs.
