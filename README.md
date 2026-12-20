# <img src="src/Playground/wwwroot/mark.svg" width="72" alt="Seal holding a tape measure"> SealVector

SealVector is an embedded .NET 10 vector database. Store vectors alongside text and metadata,
filter records and rank the nearest matches in your application. You can supply vectors
directly or use an embedding provider to turn text into vectors.

**[Library](#embedded-library)** · [Quick start](#quick-start-with-vectors) · [Insert flow](#1-insert-or-update-teams) · [Search flow](#2-search-for-a-team) · [OpenAI example](#run-the-c-example) · [API and storage](docs/api.md)

**[Playground](#sports-search-playground)** · [Offline demo](#five-minute-offline-demo) · [Live search](#live-search-demo) · [Screenshots](#playground-screenshots) · [Telemetry](#search-telemetry)

## Embedded library

Upgrading from 1.x? See the [2.0 namespace migration guide](docs/migration-2.md) before rebuilding.

Start with a small in-memory collection. Flat search scores every record and provides
an exact baseline for comparing IVF and HNSW. The [worked examples](docs/guide.md)
walk through scoring, indexing, compression and projection.

### Quick start with vectors

From the repository root, create a console app with the .NET 10 SDK and reference the library.

```sh
dotnet new console -f net10.0 -o artifacts/TeamVectors
dotnet add artifacts/TeamVectors reference src/SealVector/SealVector.csproj
```

Replace `artifacts/TeamVectors/Program.cs` with this example. The two coordinates per team
are sample data, so you can run it offline without an API key.

```csharp
using SealVector.Collections;
using SealVector.Models.Collections;
using SealVector.Models.Embeddings;
using SealVector.Storage;

var db = new VectorDatabase();
var teams = db.Create("teams", new CollectionSpec(new VectorSpace("pitch-demo", 2)));
teams.UpsertVector(new VectorRecord("mun", "Manchester United", [1, 0],
    new Dictionary<string, string> { ["age"] = "Senior" }));
teams.UpsertVector(new VectorRecord("mun-19", "Manchester United U19", [3, 4],
    new Dictionary<string, string> { ["age"] = "U19" }));

var hits = teams.SearchVector([1, 0], 5, new Dictionary<string, string> { ["age"] = "Senior" });
Console.WriteLine($"{hits[0].Text} {hits[0].Score:F3}");
SnapshotStore.Save("./artifacts/team-snapshot", "teams", teams);
var restored = SnapshotStore.Load("./artifacts/team-snapshot", "teams");
```

Run `dotnet run --project artifacts/TeamVectors`. The age filter leaves only the senior team,
so the output is `Manchester United 1.000`. The snapshot saves both records to `./artifacts/team-snapshot`
and loads them into a new collection.

Supply your own `IEmbeddingProvider` for text or use `SealVector.Embeddings`.
The [client SDK](src/SealVector.Client/VectorClient.cs) covers remote collection and record operations.
Build packages locally with [the release commands](docs/api.md#packages).

### How OpenAI turns a team name into a search result

The [C# example](#run-the-c-example) uses `text-embedding-3-small` with 256 dimensions for both
writes and queries. OpenAI produces the vectors. SealVector stores the records, applies filters
and ranks matches locally. Both operations go through [VectorCollection](src/SealVector/Collections/VectorCollection.cs).

#### 1. Insert or update teams

`UpsertBatchAsync` accepts records with or without vectors. For Manchester United and Leeds
United, the example supplies only the names and IDs, so the provider embeds both names in one request.

```mermaid
sequenceDiagram
    participant App as .NET application
    participant Teams as VectorCollection
    participant Write as VectorImport
    participant Provider as OpenAiProvider
    participant API as OpenAI API
    participant Index as VectorIndex

    App->>Teams: UpsertBatchAsync with team records
    Teams->>Write: ApplyAsync with provider and inputs
    Write->>Index: Read the collection vector space
    Index-->>Write: text-embedding-3-small, 256 dimensions
    Write->>Write: Validate supplied vectors and collect labels that need embedding
    opt Rows without coordinates
        Write->>Provider: Embed labels without vectors
        Provider->>API: POST /v1/embeddings
        API-->>Provider: Vectors and token usage
        Provider->>Provider: Validate and reorder by input index
        Provider-->>Write: Ordered vectors and usage
    end
    Write->>Write: Attach vectors to records
    Write->>Index: UpsertBatch with all validated records
    Index-->>Write: Batch committed in memory
    Write-->>Teams: Input token count
    Teams-->>App: Input token count
```

[VectorImport](src/SealVector.Logic/Collections/VectorImport.cs) validates the whole batch before writing.
A row with an existing ID replaces the previous record. If the provider fails, the collection stays unchanged.

#### 2. Search for a team

`SearchAsync` embeds **Man Utd** once and compares the query with the stored team vectors.
If you already have the query coordinates, call `SearchVector` to skip the provider.

```mermaid
sequenceDiagram
    participant App as .NET application
    participant Teams as VectorCollection
    participant Search as SearchService
    participant Provider as OpenAiProvider
    participant API as OpenAI API
    participant Index as VectorIndex

    App->>Teams: SearchAsync with Man Utd and top K of 2
    Teams->>Search: RankAsync with provider and query
    Search->>Index: Read the collection vector space
    Index-->>Search: text-embedding-3-small, 256 dimensions
    Search->>Provider: Embed Man Utd
    Provider->>API: POST /v1/embeddings
    API-->>Provider: Vector and token usage
    Provider->>Provider: Validate response
    Provider-->>Search: Decoded embedding
    Search->>Index: SearchVector with coordinates, filters and top K
    Index->>Index: Validate vector and select candidates
    Index->>Index: Apply filters and rank by cosine
    Index-->>Search: Ranked hits
    Search-->>Teams: Hits, timings and usage
    Teams-->>App: Hits and input token count
```

[SearchService](src/SealVector.Logic/Search/SearchService.cs) delegates scoring to
[VectorIndex](src/SealVector.Models/Collections/VectorIndex.cs). By default it scans every team.
IVF and HNSW narrow the candidate set before filtering and scoring.

### What goes to OpenAI

[OpenAiProvider](src/SealVector.Embeddings/OpenAiProvider.cs) sends labels to
`POST https://api.openai.com/v1/embeddings` using an HTTP client from the host. The standalone
C# example below calls the provider directly for two clubs, bypassing the Playground replay.

```json
{
  "model": "text-embedding-3-small",
  "dimensions": 256,
  "input": ["Manchester United", "Leeds United"],
  "encoding_format": "float"
}
```

Only the text goes into `input`. The ID and attributes stay local.
[EmbeddingDecoder](src/SealVector.Embeddings/Protocol/EmbeddingDecoder.cs) uses each response item's
`index` to restore the original order, checks the coordinate count and values, and reads
`usage.prompt_tokens`. A malformed response stops the import before any team is written.

### Run the C# example

This example makes **two billable requests** and uses the existing `OPENAI_API_KEY` environment
variable. To try the same labels offline, try the [Playground](#sports-search-playground).
From the repository root, create a small console project in the ignored artifacts folder.

```sh
dotnet new console -f net10.0 -o artifacts/TeamSearch
dotnet add artifacts/TeamSearch reference src/SealVector/SealVector.csproj
dotnet add artifacts/TeamSearch reference src/SealVector.Embeddings/SealVector.Embeddings.csproj
dotnet add artifacts/TeamSearch package Microsoft.Extensions.Hosting --version 10.0.15
```

Replace `artifacts/TeamSearch/Program.cs` with the following code. The host validates the key
at startup and supplies [IEmbeddingProvider](src/SealVector.Abstractions/Embeddings/IEmbeddingProvider.cs).
The collection only needs that interface, so a different provider can use the same search code.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SealVector.Abstractions.Embeddings;
using SealVector.Collections;
using SealVector.Embeddings;
using SealVector.Embeddings.Hosting;
using SealVector.Models.Collections;
using SealVector.Models.Embeddings;

var builder = Host.CreateApplicationBuilder(args);
var key = builder.Configuration[OpenAiOptions.KEY];
builder.Services.AddOpenAiAccess(key);
builder.Services.AddEmbeddingTransport();
builder.Services.AddSingleton<IEmbeddingProvider, OpenAiProvider>();

using var host = builder.Build();
await host.StartAsync();
try
{
    var provider = host.Services.GetRequiredService<IEmbeddingProvider>();
    var token = host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
    const int WIDTH = 256;
    const int TOP_K = 2;
    var space = new VectorSpace(OpenAiOptions.SMALL, WIDTH);
    var teams = new VectorCollection(new CollectionSpec(space));

    VectorInput[] clubs =
    [
        new(new RecordId("mun"), "Manchester United"),
        new(new RecordId("lee"), "Leeds United")
    ];
    int writeTokens = await teams.UpsertBatchAsync(provider, clubs, token);
    var (hits, queryTokens) = await teams.SearchAsync(provider, "Man Utd", TOP_K, token: token);

    Console.WriteLine($"Stored {teams.Count} teams, {teams.Get("mun")!.Vector.Length} dimensions each");
    foreach (var hit in hits)
    {
        Console.WriteLine($"{hit.Text,-20} {hit.Score:F5}");
    }
    Console.WriteLine($"Input tokens: {writeTokens} for clubs, {queryTokens} for search");
}
finally
{
    await host.StopAsync();
}
```

Run `dotnet run --project artifacts/TeamSearch`. Here are the application lines from a live run.

```text
Stored 2 teams, 256 dimensions each
Manchester United    0.86715
Leeds United         0.65177
Input tokens: 5 for clubs, 3 for search
```

The [Playground](#what-the-first-result-means) uses a previously recorded batch.
This example requests fresh vectors for two teams. Scores can vary slightly between runs.
To search again without another API call, reuse a query vector
from the same model and width with `teams.SearchVector(queryVector, TOP_K)`.

### Hybrid ranking and identity checks

Vector ranking is the default. To try the hybrid scorer with the .NET client, start
the [Playground](#sports-search-playground) and reference [SealVector.Client](src/SealVector.Client)
in a console app. This request uses the captured **Man Utd** vector and requires no API key.

```csharp
using SealVector.Client;
using SealVector.Transport.Wire;

using var http = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:5274/") };
var client = new VectorClient(http);
var senior = new Dictionary<string, string> { ["age"] = "Senior", ["gender"] = "Men" };
var request = new SearchRequest("Man Utd", TopK: 5, Filter: senior) { Hybrid = true };
var result = await client.SearchAsync("teams", request);
foreach (var hit in result.Hits)
{
    Console.WriteLine($"{hit.Text}  raw {hit.Score:F3}  label {hit.Hybrid!.Lexical:F3}  total {hit.Hybrid.Combined:F3}");
}
```

The HTTP equivalent adds `"hybrid": true` to a text query. The index applies hard filters
and returns up to `max(50, topK)` candidates. Hybrid mode accepts 1–100 results.
[HybridRanking](src/SealVector.Models/Search/HybridRanking.cs) averages two signals
and breaks ties by ordinal record ID. The original metric remains in `score`.

* Vector similarity uses `(cosine + 1) / 2`, `0.5 + atan(dot) / π` or `1 / (1 + distance)`.
* Label similarity uses one minus Levenshtein distance divided by the longer normalized
  length. Case and punctuation are ignored. Empty normalized labels and labels over
  256 UTF-16 code units contribute zero.

This score orders candidates. It cannot certify identity or recover candidates outside
the shortlist. In the compact replay, vector search placed 13 of 14 known teams first.
Normalized hybrid placed 12 first. Both found 14 in the top five before squad filtering.

### Reliability and performance

[CI checks](docs/reliability.md#search-regression-checks) cover search quality, graph
connectivity, vector sizes and build allocations. Each run includes downloadable CSV files.
The [HNSW tuning study](docs/graph.md) compares graph reachability, latency and recall
against FAISS on the same captured team labels and synthetic player vectors.

On 100,000 synthetic players with 1,536 features, packed Int8 recovered 495 of the
500 exact neighbors and used about one quarter of the Float32 vector bytes. Unpacking
made it slower than Flat on this machine. A narrow HNSW graph was fast but recovered
none of those neighbors. Always compare recall before choosing a latency target.

```mermaid
xychart-beta
    title "Recall at five on 100,000 synthetic players"
    x-axis ["Flat", "IVF", "HNSW", "Float32", "Half", "Int8"]
    y-axis "Recall (%)" 0 --> 100
    bar [100, 30, 0, 100, 100, 99]
```

At [one million players](docs/benchmarks/stress.csv) with 256 features, Int8 returned
498 of 500 exact neighbors in 260 MB of vector payload. The narrow graph returned two.

The [reliability report](docs/reliability.md) includes raw measurements, mutation
testing, concurrency results and instructions for reproducing each run.

### Tests and experiments

The Playground.Sports CLI runs the [labeled cases](src/Playground.Sports/corpus.json) outside the browser.
See the [measured results](docs/results.md) for the offline comparison.
Live runs require `OPENAI_API_KEY` and incur charges.

| Command | What it does |
| --- | --- |
| `dotnet test src` | Runs all project suites, including in-process HTTP checks |
| `dotnet build src -c Release` followed by `pwsh -File build/unit-coverage.ps1` | Checks at least 90% line and branch coverage per production assembly with unit tests alone |
| `dotnet run --project src/Playground.Sports` | Replays captured team searches |
| `dotnet run -c Release --project src/Playground.Sports -- --compare --study` | Runs the full offline comparison, including the 1,000-player benchmark |
| `dotnet run --project src/Playground.Sports -- --live --compare` | Sends the sports names to four OpenAI embedding configurations |
| `dotnet run --project src/Playground.Sports -- --review` | Requests live second opinions for unresolved compatible candidates |
| `dotnet run -c Release --project src/SealVector.Benchmarks -- --filter "*" --job short --inProcess` | Measures five scan implementations with BenchmarkDotNet |

Run `dotnet run --project src/Playground.Sports -- --hybrid` to check player names within a team
and position, competition names within a sport and format, and compatible squad matches.
Missing or ambiguous keys require review. Add `--review` to request paid chat review
of unresolved team shortlists.

### Clean build outputs

Use PowerShell 7 or later. From the repository root, preview the paths and sizes of the
`bin` and `obj` folders for projects listed in [SealVector.slnx](src/SealVector.slnx).

```powershell
./build/clean-artifacts.ps1
```

Stop active builds and running apps before deleting the listed folders.

```powershell
./build/clean-artifacts.ps1 -Clean
```

Add `-IncludeRoot` to either command to include the repository's own `bin` and `obj`.
The [cleanup script](build/clean-artifacts.ps1) leaves `artifacts/` and other unlisted
directories alone. Deletion bypasses the recycle bin. The next build recreates the outputs.

### Browse the solution

| Directory under [src](src) | Responsibility |
| --- | --- |
| [SealVector](src/SealVector) | Embedded API, catalog and snapshot entry points |
| [SealVector.Models](src/SealVector.Models) | Vector index aggregate, collection keys, scoring and ranking |
| [SealVector.Abstractions](src/SealVector.Abstractions) | Typed application and storage interfaces |
| [SealVector.Logic](src/SealVector.Logic) | Import, search and interactive analysis workflows |
| [SealVector.Persistence](src/SealVector.Persistence) | File snapshots and IVF and HNSW cache codecs |
| [SealVector.Embeddings](src/SealVector.Embeddings) | HTTP transport and indexed OpenAI response validation |
| [SealVector.Client](src/SealVector.Client) | Typed SDK for the HTTP API |
| [SealVector.Transport](src/SealVector.Transport) | Wire records shared by the SDK and server |
| [SealVector.Resolution.Contracts](src/SealVector.Resolution.Contracts) | Shared identities, deterministic matching rules and resolution contracts |
| [SealVector.Resolution](src/SealVector.Resolution) | Team resolution, shortlist validation and optional chat review |
| [Playground.Models](src/Playground.Models) | Sports corpus, team translations, experiment settings and evaluation results |
| [Playground.Abstractions](src/Playground.Abstractions) | Contracts for catalog seeding, captured vectors, sports storage, experiments and reporting |
| [Playground.Logic](src/Playground.Logic) | Experiment orchestration, evaluation, studies, embedding selection and catalog initialization |
| [Playground.Routing](src/Playground.Routing) | HTTP endpoints and request and response mappings |
| [Playground.Infrastructure](src/Playground.Infrastructure) | Corpus and replay storage, captured embeddings and provider adapters |
| [Playground](src/Playground) | Web host, DI composition, telemetry and browser modules |
| [Playground.Sports](src/Playground.Sports) | CLI arguments, host composition, bundled sports data and console reporting |
| [SealVector.Benchmarks](src/SealVector.Benchmarks) | BenchmarkDotNet scans and allocation diagnostics |
| [SealVector.Rules](src/SealVector.Rules) | Shared Roslyn errors, adapted from SimpleAgent |
| `<Project>.Tests` | Unit tests for each library, host, analyzer and benchmark project |
| [SealVector.Tests](src/SealVector.Tests) | Facade and cross-project tests, HTTP integration and architecture checks |

Start with [the architecture guide](docs/architecture.md) and [repository instructions](AGENTS.md).
See [verification instructions](docs/api.md#verification) for analyzer probes, Playwright and a published-server smoke test.

## Sports search Playground

The [Playground](src/Playground) is an ASP.NET Core example of the library in a sportsbook
back office. Search teams, players and championships, inspect the scores and decide whether
two provider labels refer to the same squad.

### Run the Playground

Run this command from the repository root with the .NET 10 SDK.

```sh
dotnet run --project src/Playground -- --urls http://127.0.0.1:5274
```

For Docker, run `docker compose up --build` instead. This starts the same offline catalog
with [Grafana](http://127.0.0.1:3000). See [running the demo](docs/compose.md) for live mode and cleanup.

Open [Sports search](http://127.0.0.1:5274). Start with **Man Utd** in **Teams** and select
**Manchester United Women**. Compare the squad attributes, then choose **Men** and **Senior**
in the filters. On a phone, tap **Filters** to expand them. **Reset** clears all filters.

![Search for Man Utd with five ranked clubs and a squad inspector](docs/search.png)

**Scope.** This is a single-process learning project. Use a trusted loopback interface.
The web catalog starts from the fixtures each time and keeps edits in memory.
The embedded snapshot API provides explicit persistence. There is no authentication,
write-ahead log, replication, or multi-user durability guarantee.

### Five-minute offline demo

| Action | What to look for |
| --- | --- |
| [Search](http://127.0.0.1:5274/#search) for **Man Utd** and choose **Explain result** | Follow dimension 87 through the dot product. Compare the query with the nearest clubs on the map. |
| Open [Resolution](http://127.0.0.1:5274/#resolution) | Select Manchester United U19 and inspect the age conflict. Switch to **Ambiguous name** and decide whether to link **United**. |
| Open [Benchmarks](http://127.0.0.1:5274/#benchmarks) on **teams** | Choose **IVF · p1** and then **IVF · p8**. Check how searching more clusters changes recall and latency. |
| Choose **Packed · Int8** | Compare 6,240 vector bytes with Flat's 24,576 bytes. Check whether unpacking costs time on your machine. |

For a deeper comparison, use [held-out queries](docs/graph.md) and follow a request
through the [architecture diagrams](docs/architecture.md#runtime-architecture).

### Search the sports catalog

- Press **/** to focus the query. Type **Leeds**, use the arrow keys to pick **Leeds United**
  and press **Enter**. Suggestions come from local records and captured labels. Typing sends no
  embedding requests. Press **?** outside an input for keyboard shortcuts.
- Set **Top K** and run the search to change the result limit. The timer adds embedding and
  index time. The footer shows both measurements and the number of input tokens separately.
- Select a result to inspect its fields, copy its record ID or **Open in vector explorer**.
  The explorer starts on the selected record. On mobile, use **Back to results** to resume browsing.
- Switch to **Championships** and filter by **Cup**, or open **Players** and filter by team.
  Players are fictional. After you create a custom collection, the collection picker lists all
  available collections.

### What the first result means

For **Man Utd** in the bundled 256-dimensional replay, Manchester United scores 0.86713. Manchester United Women
scores 0.72500 and Manchester United U19 scores 0.69125. The first link has a confirmed alias and
matching attributes. The other squads have different identities. Cosine similarity is not a probability.
The [labeled cases](src/Playground.Sports/corpus.json) include a women's team arriving under the bare
name “Manchester United” and two inputs that should remain unmatched.

### Offline and live runs

The default server replays captured OpenAI vectors. It rejects uncaptured labels such as
**Man Un**. For arbitrary text offline, create a **local-trigrams** collection and import
[clubs.csv](examples/clubs.csv) or [players.json](examples/players.json).
Local model vectors and hosted embeddings belong in different collections.

To embed new text with OpenAI, set `OPENAI_API_KEY` in the server environment and restart
the Playground with the following command. Live calls incur charges. The browser never receives the key.

```sh
dotnet run --project src/Playground -- --urls http://127.0.0.1:5274 --EnableOpenAI=true
```

The [provider router](src/Playground.Logic/Embedding/SportsProvider.cs) checks the replay and
[per-host cache](src/Playground.Infrastructure/Embedding/CachedEmbeddings.cs) before calling OpenAI.
The cache keeps up to 256 exact labels of at most 512 UTF-16 code units and their vectors,
keyed by model and dimensions, until FIFO eviction or restart. Concurrent requests share work for each
missing label in the same vector space. Unrelated labels can run in parallel. Each batch reports
its input tokens to the initiating caller. Joining a live batch reports its source and zero extra
tokens. A cache hit means all requested live vectors were already stored. The last caller to
cancel stops the provider request. Failed and abandoned responses are never stored.

### Live search demo

The sparkle in the header shows that the selected collection can use OpenAI. This recording
starts with a saved vector for **Man Utd**. Submitting **Man Un** to
`POST /api/collections/teams/search` sends the shorter label to
`text-embedding-3-small`. On the first request, watch the signal pulse while the request runs, then look for
**OpenAI** and **2 tokens** below the results. The server ranks the teams locally.

![A real Man Un query goes through OpenAI vectorization and returns five ranked teams](docs/live-search.gif)

The animation appears after 120 ms for a possible live request. The footer confirms the source.
**Cached vector** means a live vector was already in memory. **Saved vector** means the server reused a captured
embedding. **Local** means it used the character model. **Supplied vector** means the search
already had coordinates.

In the recorded run, **Man Un** returned Manchester United Women, Manchester City and
Manchester United in that order. Selecting **Manchester United** from the suggestions
submits the full name instead. Repeat **Man Un** on the same host to see **Cached vector**
and zero input tokens.

### Playground screenshots

#### Explain a result

Choose **Explain result** on Manchester United and drag the dimension slider.
At dimension 87, the two values multiply to about 0.00316. Summing all 256
products and dividing by the product of the vector lengths gives cosine 0.86713.
The query and records share a temporary two-dimensional projection. Opening
this inspector makes no additional embedding request.

![Query and team vectors, cosine arithmetic and the query neighborhood](docs/explanation.png)

#### Hybrid ranking

Choose **Hybrid** beside **Top K** to rerank a text query. Select a result to compare
its vector and label contributions. Switch back to **Vector** for the raw ranking.

![Hybrid search results with the two signals in the record inspector](docs/hybrid.png)

#### Resolve an incoming team

Open **Resolution** and run **Man Utd**. Compare Manchester United with the U19 squad.
Both labels score well, but only the senior side matches all four incoming attributes and
the registered alias. Choose **Ambiguous name** to try **United**. Inspect each candidate,
then link one or keep the feed separate. Manual decisions last for this comparison only.

The [resolution endpoint](docs/api.md#resolve-a-team) shares identity rules with the CLI.
To allow paid chat review, set `OPENAI_API_KEY` and pass `--EnableReview=true` to the host.
This is independent of live embeddings. **Request AI review** sends the label, squad and
up to five eligible candidates to OpenAI. A model suggestion always needs operator review.

![Checking the Man Utd alias against senior, youth and international teams](docs/resolution.png)

#### Where chat review fits

In the two applications, [shared registration methods](src/SealVector.Embeddings/Hosting/EmbeddingServices.cs)
encapsulate the options validation, HTTP factory and decoder setup shown above.
[Playground.Sports composition](src/Playground.Sports/Hosting/Composition.cs) registers only the clients requested
by the CLI flags. A replay-only run creates neither a live embedding provider nor a chat client.

The Playground.Sports experiment adds a separate, optional identity check. A high score alone could link
a youth squad to the senior side. [IdentityRules](src/SealVector.Resolution.Contracts/Matching/IdentityRules.cs) checks
sport, country, age and gender and looks for a unique exact name or confirmed alias.
When `--review` is enabled and a case is unresolved, [Review](src/SealVector.Resolution/Matching/Review.cs)
passes the first five compatible candidates to
[ChatTeamReviewer](src/SealVector.Resolution/Adapters/ChatTeamReviewer.cs) through `ITeamReviewer`.
The chat client sees the source label, attributes and shortlisted IDs and names. The expected
answer stays in the evaluation code. Only an exact shortlisted ID is accepted. An empty
shortlist skips the call, and `NONE` or any unexpected ID leaves the case unresolved.

#### Collections

Create a collection, choose a model and index, then import team records from CSV or JSON.
For **teams**, the browser posts the rows to `POST /api/collections/teams/records`.
A mixed batch can contain a supplied vector, a captured label such as **Manchester United**
and a new label such as **Harbor Athletic**. With live access enabled and a cold cache,
only **Harbor Athletic** needs a live embedding.

For fixtures, import [events.json](examples/events.json) into a local-trigrams collection
and filter on home, away, competition and UTC kickoff. The same clubs can play twice in one week.

![Collection setup and the team catalog](docs/collections.png)

#### Vector explorer

Select a team to compare its position in the two-dimensional projection with its neighbors
in the original embedding space.

![Manchester United and its nearest neighbors in Vector explorer](docs/explorer.png)

#### Benchmarks

Compare any measured strategy with Flat on the selected collection. Recall uses a 0–100%
scale. The other charts scale each pair to the larger value. Smaller latency and payload
are preferable. Sort by p95, recall, vector bytes or build allocations. **Run again**
preserves both controls. The measurements below come from one run on the bundled teams.

![Index recall, latency, build time and memory measurements](docs/benchmarks.png)

### Search telemetry

Structured search logs report timings, tokens, cache hits and result counts.
To export spans and metrics to a trusted OTLP collector, set
`OTEL_EXPORTER_OTLP_ENDPOINT` and start the Playground with `--EnableTelemetry=true`.
Export is off by default. See the [signal list](docs/architecture.md#dependency-injection-and-service-lifetimes)
for the metric names and units.

The [Compose demo](docs/compose.md) includes an OpenTelemetry Collector, Prometheus
and a provisioned Grafana dashboard. This offline run includes a rejected uncaptured label.

![Search volume, embedding tokens, failures and mean times per search mode](docs/telemetry.png)

---

The Playground serves its assets locally, including [Inter](src/Playground/wwwroot/fonts/LICENSE.txt)
and [flag-icons](src/Playground/wwwroot/flags/LICENSE.txt). The stadium image is AI-generated.
The illustrated badges are original examples and do not represent official club branding.

Released under the [MIT license](LICENSE).
