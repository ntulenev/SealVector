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

## Mutation tests

Run one suite at a time in a clean checkout. Stryker instruments build outputs during
each run. Keep regular builds and coverage runs separate.

```powershell
pwsh -File build/mutations.ps1 -Suite ranking
pwsh -File build/mutations.ps1 -Suite identity
pwsh -File build/mutations.ps1 -Suite provider
```

The pinned tool writes HTML and JSON to `artifacts/mutations/<suite>/reports`.
Each suite selects its production files and relevant tests in the script. Scores
apply only to those files. No dashboard or API credentials are required.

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

## Player benchmark

Run from the repository root with .NET 10. Large and stress runs are opt-in and
can take minutes and several GB of RAM.

```powershell
dotnet build src/Benchmarks -c Release
foreach ($profile in 'small','medium','large','stress') {
    dotnet run --no-build -c Release --project src/Benchmarks -- --scale $profile
}
dotnet run --no-build -c Release --project src/Benchmarks -- --mixed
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
