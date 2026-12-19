# <img src="src/Playground/wwwroot/mark.svg" width="72" alt="Seal holding a tape measure"> SealVector

An embedded .NET 10 vector database with a local ASP.NET Core Playground. Search ready-made vectors
offline, or turn text into vectors with OpenAI. The engine implements the scoring functions,
bounded heap, Flat, IVF, HNSW, packed scans, PCA and binary storage in C#.

**Try it in a minute** with the .NET 10 SDK. Run from the repository root.

```sh
dotnet run --project src/Playground -- --urls http://127.0.0.1:5274
```

For Docker, run `docker compose up --build` instead. This starts the same offline catalog
with [Grafana](http://127.0.0.1:3000). See [running the demo](docs/compose.md) for live mode and cleanup.

Open [Sports search](http://127.0.0.1:5274). Start with **Man Utd** in **Teams** and select
**Manchester United Women**. Compare the squad attributes, then choose **Men** and **Senior**
in the filters. On a phone, tap **Filters** to expand them. **Reset** clears all filters.

![Search for Man Utd with five ranked clubs and a squad inspector](docs/search.png)

[Live search demo](#live-search-demo) · [Insert flow](#1-insert-or-update-teams) · [Search flow](#2-search-for-a-team) · [Playground screenshots](#playground-screenshots) · [Worked examples](docs/guide.md) · [Measured results](docs/results.md) · [API and storage](docs/api.md)

## Five-minute offline demo

| Action | What to look for |
| --- | --- |
| [Search](http://127.0.0.1:5274/#search) for **Man Utd** and choose **Explain result** | Follow dimension 87 through the dot product. Compare the query with the nearest clubs on the map. |
| Open [Resolution](http://127.0.0.1:5274/#resolution) | Select Manchester United U19 and inspect the age conflict. Switch to **Ambiguous name** and decide whether to link **United**. |
| Open [Benchmarks](http://127.0.0.1:5274/#benchmarks) on **teams** | Choose **IVF · p1** and then **IVF · p8**. Check how searching more clusters changes recall and latency. |
| Choose **Packed · Int8** | Compare 6,240 vector bytes with Flat's 24,576 bytes. Check whether unpacking costs time on your machine. |

For a deeper comparison, use [held-out queries](docs/graph.md) and follow a request
through the [architecture diagrams](docs/architecture.md#runtime-architecture).

## Search the sports catalog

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

The Playground serves its assets locally, including [Inter](src/Playground/wwwroot/fonts/LICENSE.txt)
and [flag-icons](src/Playground/wwwroot/flags/LICENSE.txt). The stadium image is AI-generated.
The illustrated badges are original examples and do not represent official club branding.

## Live search demo

The sparkle in the header shows that the selected collection can use OpenAI. This recording
starts with a saved vector for **Man Utd**. Submitting **Man Un** sends the shorter label to
`text-embedding-3-small`. On the first request, watch the signal pulse while the request runs, then look for
**OpenAI** and **2 tokens** below the results. The server ranks the teams locally.

![A real Man Un query goes through OpenAI vectorization and returns five ranked teams](docs/live-search.gif)

The animation appears after 120 ms for a possible live request. The footer confirms the source.
**Cached vector** means a live vector was already in memory. **Saved vector** means the server reused a captured
embedding. **Local** means it used the character model. **Supplied vector** means the search
already had coordinates. See [offline and live runs](#offline-and-live-runs) for startup options.

## What the first result means

In the bundled 256-dimensional replay, Manchester United scores 0.86713. Manchester United Women
scores 0.72500 and Manchester United U19 scores 0.69125. The first link has a confirmed alias and
matching attributes. The other squads have different identities. Cosine similarity is not a probability.
The [labeled cases](src/Sports/corpus.json) include a women's team arriving under the bare
name “Manchester United” and two inputs that should remain unmatched.

## Use the embedded library

```csharp
using SealVector;

var db = new VectorDatabase();
var teams = db.Create("teams", new CollectionSpec(new VectorSpace("pitch-demo", 2)));
teams.UpsertVector(new VectorRecord("mun", "Manchester United", [1, 0],
    new Dictionary<string, string> { ["age"] = "Senior" }));
teams.UpsertVector(new VectorRecord("mun-19", "Manchester United U19", [3, 4],
    new Dictionary<string, string> { ["age"] = "U19" }));

var hits = teams.SearchVector([1, 0], 5, new Dictionary<string, string> { ["age"] = "Senior" });
Console.WriteLine($"{hits[0].Text} {hits[0].Score:F3}");
SnapshotStore.Save("./data", "teams", teams);
var restored = SnapshotStore.Load("./data", "teams");
```

Supply your own `IEmbeddingProvider` for text or use `SealVector.Embeddings`.
The [client SDK](src/SealVector.Client/VectorClient.cs) covers remote collection and record operations.
Build packages locally with [the release commands](docs/api.md#packages).

## How OpenAI turns a team name into a search result

SealVector uses **embeddings** for search. The model turns each label into a list of numbers.
The engine stores those numbers alongside the original team ID, text and metadata.
The Playground uses the same model and vector width for writes and queries. The diagrams follow
the default `teams` collection with live OpenAI access enabled. Only the OpenAI API runs remotely.

### 1. Insert or update teams

Import a CSV or JSON file in **Collections**. The browser sends the rows to
`POST /api/collections/teams/records`. For example, a batch can contain a supplied vector,
a captured label like **Manchester United** and a new label like **Harbor Athletic**.
On a cold cache, only **Harbor Athletic** needs a live embedding.

```mermaid
sequenceDiagram
    participant UI as Playground
    participant Write as ImportService
    participant Router as SportsProvider
    participant Provider as OpenAiProvider
    participant API as OpenAI API
    participant Index as VectorIndex

    UI->>Write: POST team records
    Write->>Index: Read the teams vector space
    Index-->>Write: text-embedding-3-small, 256 dimensions
    Write->>Write: Validate supplied vectors
    opt Rows without coordinates
        Write->>Router: Labels only
        Router->>Router: Reuse captured vectors
        Router->>Router: Check the host cache by model, width and exact label
        opt Missing from replay and cache
            Router->>Provider: Batch missing labels
            Provider->>API: POST /v1/embeddings
            API-->>Provider: Vectors and token usage
            Provider->>Provider: Validate and reorder
            Provider-->>Router: Decoded batch
        end
        Router-->>Write: Ordered vectors and usage
    end
    Write->>Write: Attach vectors to records
    Write->>Index: UpsertBatch with all validated records
    Index-->>Write: Batch committed in memory
    Write-->>UI: Input token count
```

[VectorImport](src/SealVector.Logic/Collections/VectorImport.cs) validates the whole batch before writing.
A row with an existing ID replaces the previous record. If the provider fails, the collection stays unchanged.

### 2. Search for a team

Submit **Man Un** with **Top K** set to **5**. The browser sends the query and any selected
filters to `POST /api/collections/teams/search`. Only the query needs a vector at search time.

```mermaid
sequenceDiagram
    participant UI as Playground
    participant Search as SearchService
    participant Router as SportsProvider
    participant Provider as OpenAiProvider
    participant API as OpenAI API
    participant Index as VectorIndex

    UI->>Search: POST search request
    Search->>Search: Validate query and top K
    Search->>Index: Read the teams vector space
    Index-->>Search: text-embedding-3-small, 256 dimensions
    opt Text query
        Search->>Router: Embed query text
        alt Captured label such as Man Utd
            Router-->>Search: Saved vector, zero tokens
        else Repeated live label in the host cache
            Router-->>Search: Cached vector, zero tokens
        else New label such as Man Un
            Router->>Provider: Embed Man Un
            Provider->>API: POST /v1/embeddings
            API-->>Provider: Vector and token usage
            Provider->>Provider: Validate response
            Provider-->>Router: Decoded embedding
            Router-->>Search: Vector and usage
        end
    end
    Search->>Index: SearchVector with vector, filters and top K
    Index->>Index: Validate vector
    Index->>Index: Select candidates
    Index->>Index: Apply filters
    Index->>Index: Rank by cosine
    Index-->>Search: Filtered vector shortlist
    opt Hybrid text search
        Search->>Search: Combine label and vector similarity, then take top K
    end
    Search-->>UI: Hits, timings and usage
    UI->>UI: Show ranked teams
```

[SearchService](src/SealVector.Logic/Search/SearchService.cs) skips the provider for a supplied vector.
[VectorIndex](src/SealVector.Models/Collections/VectorIndex.cs) scans all teams by default.
IVF and HNSW narrow the candidate set before filtering and scoring. Stored teams stay on the server.
In offline mode, an uncaptured label in this collection returns an error before writing or ranking.

### Hybrid ranking and identity checks

Vector ranking is the default. To try the hybrid scorer with the .NET client, run
the Playground and use the same search endpoint with the optional flag.

```csharp
using SealVector.Client;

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

Run `dotnet run --project src/Sports -- --hybrid` to check player names within a team
and position, competition names within a sport and format, and compatible squad matches.
Missing or ambiguous keys require review. Add `--review` to request paid chat review
of unresolved team shortlists. For fixtures, import [events.json](examples/events.json)
into a local-trigrams collection and filter on home, away, competition and UTC kickoff.
The same clubs can play twice in one week.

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
variable. To try the same labels offline, use the Playground at the top of this page.
From the repository root, create a small console project in the ignored artifacts folder.

```sh
dotnet new console -f net10.0 -o artifacts/TeamSearch
dotnet add artifacts/TeamSearch reference src/SealVector.Embeddings/SealVector.Embeddings.csproj
dotnet add artifacts/TeamSearch package Microsoft.Extensions.Hosting --version 10.0.15
```

Replace `artifacts/TeamSearch/Program.cs` with the following code. The host validates the key
at startup and supplies [IEmbeddingProvider](src/SealVector.Abstractions/Embeddings/IEmbeddingProvider.cs).
The collection only needs that interface, so a different provider can use the same search code.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SealVector;
using SealVector.Embeddings;

var builder = Host.CreateApplicationBuilder(args);
var key = builder.Configuration[OpenAiOptions.KEY];
builder.Services.AddOptions<OpenAiOptions>()
    .Configure(options => options.ApiKey = key)
    .Validate(options => !string.IsNullOrWhiteSpace(options.ApiKey), "Set OPENAI_API_KEY.")
    .ValidateOnStart();
builder.Services.AddHttpClient();
builder.Services.AddSingleton<IEmbeddingDecoder, EmbeddingDecoder>();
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

The opening example uses a previously recorded batch. This example requests fresh vectors
for a smaller batch. Treat the scores as measurements from each run. The useful check here
is which team ranks first. To search again without another API call, reuse a query vector
from the same model and width with `teams.SearchVector(queryVector, TOP_K)`.

### Where chat review fits

In the two applications, [shared registration methods](src/SealVector.Embeddings/Hosting/EmbeddingServices.cs)
encapsulate the options validation, HTTP factory and decoder setup shown above.
[Sports composition](src/Sports/Hosting/Composition.cs) registers only the clients requested
by the CLI flags. A replay-only run creates neither a live embedding provider nor a chat client.

The Playground's [provider router](src/Playground/Embedding/SportsProvider.cs) reuses captured
labels and checks a [per-host cache](src/Playground/Embedding/CachedEmbeddings.cs)
before calling OpenAI. It retains up to 256 exact labels of at most 512 UTF-16 code units
and their vectors in memory, keyed by model and dimensions, until FIFO eviction or restart.
Live batches share one gate so concurrent misses cannot double bill a successful fill.
Unrelated live queries can wait behind a slow request. Failed responses are never stored. The console example above calls
the hosted provider directly. Neither path needs a chat completion to compute similarity.

The Sports experiment adds a separate, optional identity check. A high score alone could link
a youth squad to the senior side. [IdentityRules](src/SealVector.Resolution/Matching/IdentityRules.cs) checks
sport, country, age and gender and looks for a unique exact name or confirmed alias.
When `--review` is enabled and a case is unresolved, [Review](src/SealVector.Resolution/Matching/Review.cs)
passes compatible candidates from the top five to
[ChatTeamReviewer](src/SealVector.Resolution/Adapters/ChatTeamReviewer.cs) through `ITeamReviewer`.
The chat client sees the source label, attributes and shortlisted IDs and names. The expected
answer stays in the evaluation code. Only an exact shortlisted ID is accepted. An empty
shortlist skips the call, and `NONE` or any unexpected ID leaves the case unresolved.

## Offline and live runs

| Command | What it does |
| --- | --- |
| `dotnet test src` | Runs the xUnit suite, including in-process HTTP checks |
| `dotnet run --project src/Sports` | Replays captured team searches |
| `dotnet run -c Release --project src/Sports -- --compare --study` | Runs the full offline comparison, including the 1,000-player benchmark |
| `dotnet run --project src/Sports -- --live --compare` | Sends the sports names to four OpenAI embedding configurations |
| `dotnet run --project src/Sports -- --review` | Requests live second opinions for unresolved compatible candidates |
| `dotnet run -c Release --project src/Benchmarks -- --filter "*" --job short --inProcess` | Measures five scan implementations with BenchmarkDotNet |

Live calls incur charges. Set `OPENAI_API_KEY` in the process environment. The browser never receives
the key. The server defaults to captured inputs only for OpenAI models. To allow it to send new text
to OpenAI, add `--EnableOpenAI=true` to the server command after the separator.

Try submitting **Man Un** exactly as typed in **Teams**. It has no captured vector, so the default
offline host declines it. With live calls enabled, the server embeds the query and searches the
stored team vectors. In one live run it used two input tokens and returned Manchester United Women,
Manchester City and Manchester United in that order. A short prefix can be ambiguous. Selecting
**Manchester United** from the suggestions submits the full name instead.
Repeat **Man Un** on the same live host to see **Cached vector** and zero input tokens.

For arbitrary offline labels create a **local-trigrams** collection and import
[clubs.csv](examples/clubs.csv) or [players.json](examples/players.json).
Local model vectors and hosted embeddings belong in different collections.

**Scope.** This is a single-process learning project. Use a trusted loopback interface.
The web catalog starts from the fixtures each time and keeps edits in memory.
The embedded snapshot API provides explicit persistence. There is no authentication,
write-ahead log, replication, or multi-user durability guarantee.

### Search telemetry

Structured search logs report timings, tokens, cache hits and result counts.
To export spans and metrics to a trusted OTLP collector, set
`OTEL_EXPORTER_OTLP_ENDPOINT` and start the Playground with `--EnableTelemetry=true`.
Export is off by default. See the [signal list](docs/architecture.md#dependency-injection-and-service-lifetimes)
for the metric names and units.

The [Compose demo](docs/compose.md) includes an OpenTelemetry Collector, Prometheus
and a provisioned Grafana dashboard. This offline run includes a rejected uncaptured label.

![Search volume, embedding tokens, failures and mean times per search mode](docs/telemetry.png)

## Playground screenshots

### Resolve an incoming team

Open **Resolution** and run **Man Utd**. Compare Manchester United with the U19 squad.
Both labels score well, but only the senior side matches all four incoming attributes and
the registered alias. Choose **Ambiguous name** to try **United**. Inspect each candidate,
then link one or keep the feed separate. Manual decisions last for this comparison only.

The [resolution endpoint](docs/api.md#resolve-a-team) shares identity rules with the CLI.
To allow paid chat review, set `OPENAI_API_KEY` and pass `--EnableReview=true` to the host.
This is independent of live embeddings. **Request AI review** sends the label, squad and
up to five eligible candidates to OpenAI. A model suggestion always needs operator review.

![Checking the Man Utd alias against senior, youth and international teams](docs/resolution.png)

### Explain a result

Choose **Explain result** on Manchester United and drag the dimension slider.
At dimension 87, the two values multiply to about 0.00316. Summing all 256
products and dividing by the product of the vector lengths gives cosine 0.86713.
The query and records share a temporary two-dimensional projection. Opening
this inspector makes no additional embedding request.

![Query and team vectors, cosine arithmetic and the query neighborhood](docs/explanation.png)

### Hybrid ranking

Choose **Hybrid** beside **Top K** to rerank a text query. Select a result to compare
its vector and label contributions. Switch back to **Vector** for the raw ranking.

![Hybrid search results with the two signals in the record inspector](docs/hybrid.png)

### Collections

Create a collection, choose a model and index, then import team records from CSV or JSON.

![Collection setup and the team catalog](docs/collections.png)

### Vector explorer

Select a team to compare its position in the two-dimensional projection with its neighbors
in the original embedding space.

![Manchester United and its nearest neighbors in Vector explorer](docs/explorer.png)

### Benchmarks

Compare any measured strategy with Flat on the selected collection. Recall uses a 0–100%
scale. The other charts scale each pair to the larger value. Smaller latency and payload
are preferable. Sort by p95, recall, vector bytes or build allocations. **Run again**
preserves both controls. The measurements below come from one run on the bundled teams.

![Index recall, latency, build time and memory measurements](docs/benchmarks.png)

## Reliability and performance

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

## Domain boundaries

A collection name and a record ID are different types. The typed catalog opens the `teams`
collection with a `CollectionName`, and the index accepts a `RecordId` for one team. The embedded
API above keeps its string-based entry points. Both paths use the same aggregate.
[See the typed example](docs/architecture.md#aggregate-and-identity-boundaries).

The sports example also distinguishes `TeamId`, `ChampionshipId` and `PlayerId`.
When the corpus loads, a player's team name must resolve to exactly one team.
The [roster](src/SealVector.Resolution/Roster) keeps that team ID, so a player cannot accidentally become
the target of a team identity match.

## Browse the solution

| Directory under [src](src) | Responsibility |
| --- | --- |
| [SealVector](src/SealVector) | Embedded API, catalog and compatibility with earlier 1.x clients |
| [SealVector.Models](src/SealVector.Models) | Vector index aggregate, collection keys, scoring and ranking |
| [SealVector.Abstractions](src/SealVector.Abstractions) | Typed application and storage interfaces |
| [SealVector.Logic](src/SealVector.Logic) | Import, search and interactive analysis workflows |
| [SealVector.Persistence](src/SealVector.Persistence) | File snapshots and IVF and HNSW cache codecs |
| [SealVector.Embeddings](src/SealVector.Embeddings) | HTTP transport and indexed OpenAI response validation |
| [SealVector.Client](src/SealVector.Client) | Typed SDK for the HTTP API |
| [SealVector.Transport](src/SealVector.Transport) | Wire records shared by the SDK and server |
| [SealVector.Resolution](src/SealVector.Resolution) | Shared sports identities, conflict checks and optional chat review |
| [Playground](src/Playground) | Minimal API, DI composition and browser modules |
| [Sports](src/Sports) | Labeled corpus, replay, study and review evaluation |
| [Benchmarks](src/Benchmarks) | BenchmarkDotNet scans and allocation diagnostics |
| [Rules](src/Rules) | Shared Roslyn errors, adapted from SimpleAgent |
| [SealVector.Tests](src/SealVector.Tests) | xUnit correctness, storage, mapping and API tests |

Start with [the architecture guide](docs/architecture.md) and [repository instructions](AGENTS.md).
See [verification instructions](docs/api.md#verification) for analyzer probes, Playwright and a published-server smoke test.
Released under the [MIT license](LICENSE).
