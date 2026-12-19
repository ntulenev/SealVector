# SealVector

An embedded .NET 10 vector database with a local ASP.NET Core Playground. Search ready-made vectors
offline, or turn text into vectors with OpenAI. The engine implements the scoring functions,
bounded heap, Flat, IVF, HNSW, packed scans, PCA and binary storage in C#.

**Try it in a minute** with the .NET 10 SDK. Run from the repository root.

```sh
dotnet run --project src/Playground -- --urls http://127.0.0.1:5274
```

Open [the Playground](http://127.0.0.1:5274). Search for **Man Utd**, inspect the women's squad,
then set **Gender** to **Men** and **Age** to **Senior**. Switch to **championships** and search
for **Premier League**, or open **players** and filter by team. Players are fictional.

![Search for Man Utd with five ranked clubs and a squad inspector](docs/search.png)

[Worked examples](docs/guide.md) · [Measured results](docs/results.md) · [API and storage](docs/api.md) · [Mobile screenshot](docs/mobile.png)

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
For arbitrary offline labels create a **local-trigrams** collection and import
[clubs.csv](examples/clubs.csv) or [players.json](examples/players.json).
Local model vectors and hosted embeddings belong in different collections.

**Scope.** This is a single-process learning project. Use a trusted loopback interface.
The web catalog starts from the fixtures each time and keeps edits in memory.
The embedded snapshot API provides explicit persistence. There is no authentication,
write-ahead log, replication, or multi-user durability guarantee.

## Browse the solution

| Directory under [src](src) | Responsibility |
| --- | --- |
| [SealVector](src/SealVector) | Network-free collections, indexes, snapshots, math and evaluation |
| [SealVector.Embeddings](src/SealVector.Embeddings) | HTTP transport and indexed OpenAI response validation |
| [SealVector.Client](src/SealVector.Client) | Typed SDK for the HTTP API |
| [SealVector.Transport](src/SealVector.Transport) | Wire records shared by the SDK and server |
| [Playground](src/Playground) | Minimal API, DI composition and browser modules |
| [Sports](src/Sports) | Labeled corpus, replay, identity rules and optional AI reviewer |
| [Benchmarks](src/Benchmarks) | BenchmarkDotNet scans and allocation diagnostics |
| [Rules](src/Rules) | Shared Roslyn errors, adapted from SimpleAgent |
| [SealVector.Tests](src/SealVector.Tests) | xUnit correctness, storage, mapping and API tests |

Start with [the architecture guide](docs/architecture.md) and [repository instructions](AGENTS.md).
See [verification instructions](docs/api.md#verification) for analyzer probes, Playwright and a published-server smoke test.
Released under the [MIT license](LICENSE).
