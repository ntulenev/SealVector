# Reliability and performance

## What the tests caught

The [concurrency tests](../src/SealVector.Tests/Collections/ConcurrencyTests.cs) run
four readers against one writer. Each roster replacement changes both a label and its
coordinates. Readers check that every result belongs to one generation. A Windows
snapshot race made manifest replacement fail while another store held it open.
The store now serializes manifest access within a process. Five consecutive local
runs passed after the fix. Coordinate independent processes externally.

[Generated properties](../src/SealVector.Tests/Search/RankingProperties.cs) check signed
coordinates, permutations, tied players, SIMD boundaries, scale and symmetry against
an independent arithmetic implementation. Seeds are fixed for repeatable failures.

## Search regression checks

Build in Release, then run `pwsh -File build/verify-performance.ps1`. The two CSV reports
under `artifacts/performance` also travel with each CI run as the **performance** artifact.

* The sports replay measures 15 queries against 24 captured team vectors. All 12 graph
  configurations must reach every team in an exhaustive walk. At search width 8 at least
  74 of the 75 exact neighbors must survive. At widths of 32 and above all 75 must survive.
* The seeded 1,000-player study checks six strategies against 100 held-out queries.
  The [script](../build/verify-performance.ps1) sets a recall floor per strategy and
  caps vector bytes and allocated bytes during construction. The allocation limits
  allow roughly 25% above the observed Release builds. For 256 coordinates, a packed
  Int8 row uses 256 bytes plus four bytes for its scale. The full payload is 260,000 bytes.
* Shared runners report latency without enforcing a wall-clock limit. For a stable machine
  you can add `-MaximumP95Ms 10` to require every strategy in the small player study to
  finish its 95th percentile query within 10 ms. Choose the limit from repeated local runs.

The larger [HNSW and FAISS comparison](graph.md) is a separate manual experiment.
The browser comparison uses stored rows as queries and includes self matches.
Use the held-out studies for conclusions about retrieval quality.

## Mutation tests

Run one suite at a time in a clean checkout. Stryker instruments build outputs during
each run. Keep regular builds and coverage runs separate.

```powershell
pwsh -File build/mutations.ps1 -Suite hybrid
pwsh -File build/mutations.ps1 -Suite ranking
pwsh -File build/mutations.ps1 -Suite identity
pwsh -File build/mutations.ps1 -Suite provider
```

The pinned tool writes HTML and JSON to `artifacts/mutations/<suite>/reports`.
Each suite selects its production files and relevant tests in the script. Scores
apply only to those files. No dashboard or API credentials are required.

The hybrid suite runs [HybridRankingTests](../src/SealVector.Models.Tests/HybridRankingTests.cs)
against [HybridRanking](../src/SealVector.Models/Search/HybridRanking.cs). It checks edit
distance after normalization, the input length boundary, each metric's scale, combined scores,
ordinal ties, cancellation and argument errors. CI requires at least **90%** for this suite,
checks for a fresh report with detected changes and uploads the HTML and JSON reports
as **hybrid-mutations**. The other three suites remain manual experiments.

On the v1.22.0 Windows run, Stryker 5.2.0 reported **48 of 49 tested mutants killed
(97.96%)**, with no timeouts. The first run killed 47. Checking that a null collection is
reported as `hits` caught a removed guard that previously failed later inside LINQ.
The surviving change replaces `||` with `&&` in the empty-label check. When just one
normalized label is empty, the edit distance equals the length of the other label,
so the full calculation gives the same zero similarity as the early return.

Ranking improved from **86.93% to 92.16%** on 153 tested mutants after adding
checks for missing rows, nonfinite operands and actionable validation errors.
Stryker counted 136 kills and five timeouts as detections. Eight surviving SIMD
mutations changed the dispatch or vector-loop boundary while the scalar path still
produced the expected score. Four heap comparisons changed behavior on equally
ranked entries with the same ID. These remain visible in the score. Performance
changes need benchmarks, and the collection already enforces unique active IDs.

The follow-up at `f525f3f` improved identity from 70.67% to 92.00% (69/75)
and provider handling from 57.89% to 84.21% (32/38). It exercised alias lookup,
review abstentions, cancellation, rejected HTTP responses, invalid labels and
overflowing coordinates. Remaining mutations included null guards, cancellation,
empty normalized labels and the sign of a token count. The later hybrid scorer
moves label distance into Models, so compare scores on the same revision and suite.

A second run verified hosted dependencies at `b95047a` and the expanded identity
rules at `d416148`. The latter now checks dirty roster data where both sides lack
the same attribute. It also checks that the optional review can see a sixth-ranked
club promoted into the top five by its name.

| Suite | Detected / tested | Score | Surviving changes |
| --- | ---: | ---: | --- |
| Ranking | 141 / 153 | 92.16% | SIMD dispatch and equal-ID comparisons |
| Identity | 87 / 91 | 95.60% | Three review argument guards and an early cancellation check |
| Provider | 35 / 38 | 92.11% | Null checks on space, labels and response content |

Removing those provider guards still caused downstream argument failures in
the tests. The early review check can avoid ranking on cancellation even when
the next stage also observes cancellation. The guards remain in production.
Each score refers to tested mutants only, with compiler failures reported
separately by Stryker.

## Hosted search checks

The [smoke script](../build/verify-publish.ps1) starts a locally published Playground
on a temporary loopback port. Run `pwsh -File build/verify-publish.ps1` for replay
or add `-Live` with `OPENAI_API_KEY` set to allow a paid request. Neither command
uploads a package. A live search for **Manchester Utd Football Club** put Manchester
United first with five input tokens. Repeating the label in hybrid mode returned
`cacheHit: true`, zero tokens and both scoring signals. The offline **Man Utd**
replay also consumed zero tokens and did not report a live cache hit.

[TelemetryTests](../src/SealVector.Tests/Playground/TelemetryTests.cs) sends a sampled
request through the in-process host. Its test collector checks the exported trace
and metrics for successful, failed and canceled searches, including the absence of
the test query and collection name. Export is optional in the Playground.

## Player benchmark

Run from the repository root with .NET 10. Large and stress runs are opt-in and
can take minutes and several GB of RAM.

```powershell
dotnet build src/SealVector.Benchmarks -c Release
foreach ($profile in 'small','medium','large','stress') {
    dotnet run --no-build -c Release --project src/SealVector.Benchmarks -- --scale $profile
}
dotnet run --no-build -c Release --project src/SealVector.Benchmarks -- --mixed
```

Windows, Intel Core i7-1255U, SDK 10.0.404, Release. Other development work ran on
the machine. Treat these single runs as diagnostic samples. Each profile uses seed
101 and 100 held-out, independent uniform random feature vectors after five warmups.
There is no natural team clustering in these inputs. The exact Flat top five for
each query supply the 500 reference IDs. IVF probes two of eight partitions.
HNSW uses M 4, construction width 16 and search width 32. The packed variants scan
every row. Percentiles use nearest ranks. QPS is the reciprocal of mean search time.
Build allocation measures cumulative managed allocation on the constructing thread.
Payload counts only coordinates and quantization scales. Neither is process RSS.

| Players | Width | Flat p95 | IVF p95 / recall | HNSW p95 / recall | Int8 p95 / recall |
| ---: | ---: | ---: | ---: | ---: | ---: |
| [1,000](benchmarks/small.csv) | 256 | 3.60 ms | 0.24 ms / 42.4% | 0.39 ms / 31.8% | 1.42 ms / 99.8% |
| [10,000](benchmarks/medium.csv) | 512 | 16.12 ms | 4.33 ms / 32.4% | 0.41 ms / 3.8% | 23.55 ms / 99.4% |
| [100,000](benchmarks/large.csv) | 1,536 | 352.78 ms | 85.01 ms / 30% | 0.67 ms / 0% | 801.61 ms / 99% |
| [1,000,000](benchmarks/stress.csv) | 256 | 1,006.57 ms | 125.74 ms / 37.2% | 0.42 ms / 0.4% | 1,023.42 ms / 99.6% |

Use the linked CSVs for all six variants, p50, p95, p99, throughput, build time
and memory measurements. The low approximate recall on this unstructured workload
makes Flat the baseline to beat. Re-evaluate the index parameters with real embeddings.

The [mixed run](benchmarks/mixed.csv) synchronizes four readers and one writer
for 20 rounds of 20 searches and one replacement each on 1,000 players. Flat reached
745 operations per second, IVF 458 and HNSW 1,962 with collection defaults.
IVF rebuilds on the first search after a write. Mixed throughput includes that work
and synchronization overhead. It does not measure recall.
