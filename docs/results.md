# SealVector v1.0.0 · experiment report

19 December 2026 · [Full offline output](study.txt) · [Labeled sports data](../src/Playground.Sports/corpus.json)

**Decision.** Use Flat, Float32, cosine and text-embedding-3-small at 256 dimensions for the
sports demo. All 14 known targets reached the top five. A wider vector or the larger model
did not improve that result. Flat was the simplest exact reference, and its median latency
was 3.50 µs on 24 clubs. Keep hard squad checks and an explicit unmatched outcome.
There is too little labeled data to set an automatic similarity threshold.

## How to reproduce

Use the v1.0.0 tag. The measured engine is the merge of `feature/reliability` at `c39bdcf`.
The host was Windows 11 x64, Intel Core i7-1255U, 12 logical processors, .NET SDK 10.0.404,
runtime 10.0.15 and AVX2. The release comparison used the repository replays with tiered
compilation disabled and a process limit of six logical processors.

```powershell
$env:DOTNET_TieredCompilation = '0'
$env:DOTNET_PROCESSOR_COUNT = '6'
dotnet run -c Release --project src/Playground.Sports -- --compare --study
```

Run from a directory without local replay overrides. The console uses files under
`.sealvector` first, then the included compressed batches. Replays preserve input order,
model and dimensions. `--live --compare` regenerates the four base batches. Use a fresh
dataset version when changing a name, model or dimension. Do not mix outputs across models.
`--study --refresh-extra` also requires a private `.sealvector/translations.json` array
of translated names in corpus order. The repository provides the resulting translation
vectors indexed by the English team order so no translation file is needed to reproduce
the scores. The reviewer requires a separate live `--review` run and can vary.

This is a fixed educational sample. The 16 queries contain 14 known targets and two
unmatched inputs. The corpus contains 24 clubs, 10 competitions and 12 fictional players.
Rank accuracy uses the 14 positive queries. Index recall uses all 16 queries, including
the two that should remain unlinked. It measures overlap with exact top five at identical
filter settings, here unfiltered. Network time is excluded. No threshold was fitted or
validated. The alias table is hand-authored and overlaps with the evaluation cases.

## 01–03 · Model, width and metric

| Model | Width | Top 1 | Top 5 | Team payload | Cosine p95 | Dot p95 | Max absolute score delta |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| small | 256 | 13/14 | 14/14 | 24,576 B | 11.9 µs | 8.5 µs | 0.0005863 |
| small | 512 | 13/14 | 14/14 | 49,152 B | 10.3 µs | 12.7 µs | 0.0004723 |
| small | 1,536 | 13/14 | 14/14 | 147,456 B | 17.9 µs | 16.6 µs | 0.0005479 |
| large | 256 | 12/14 | 14/14 | 24,576 B | 4.5 µs | 4.9 µs | 0.0007759 |

Cosine and dot product gave identical ordered top fives throughout. The captured vectors
were close to unit length. The small timing differences include process noise and warmup,
so they cannot establish a model-specific speed advantage at equal width. Each metric used
100 passes over 16 queries. The larger model placed United FC ahead of Manchester United
for MUFC. The bare label Manchester United pointed to the men's club even when the incoming
record described the women's team.

Each live base batch used 177 input tokens for unique corpus and query labels. The three
small batches cost an estimated $0.00001062 combined and the large batch $0.00002301.
The extra context and translation batch used 673 small-model tokens, about $0.00001346.
The published-server smoke test used five more, about $0.00000010. Estimates use the
[small](https://developers.openai.com/api/docs/models/text-embedding-3-small) and
[large](https://developers.openai.com/api/docs/models/text-embedding-3-large) standard
rates of $0.02 and $0.13 per million tokens, respectively. These are estimates before
billing adjustments. Replaying a captured query incurs no API tokens.

## 04 · Scoring throughput

Run the following separately in a fresh shell with default runtime settings.
BenchmarkDotNet 0.14.0 used a short in-process job with three warmups and three measured
iterations. Each method scored 4,096 rows of width 256 with seed 42. The first row was
the query. The measurement includes the score checksum and excludes heap selection.

```sh
dotnet run -c Release --project src/SealVector.Benchmarks -- --filter "*" --job short --inProcess
```

| Scan | Mean | Standard deviation | Allocated per scan |
| --- | ---: | ---: | ---: |
| Scalar arrays | 5,206.1 µs | 797.58 µs | 0 B |
| Contiguous scalar | 4,206.3 µs | 138.24 µs | 0 B |
| Widened SIMD | 2,083.6 µs | 62.46 µs | 0 B |
| Mapped read into rented buffer, then SIMD | 4,581.6 µs | 194.57 µs | 0 B |
| Parallel SIMD and pooled scores | 180.0 µs | 2.58 µs | 3,406 B |

SIMD took about 40% of scalar elapsed time. Reading the mapped payload into the rented
buffer added a copy. Parallel SIMD was fastest in this specific throughput test but
allocated memory and used multiple workers. The engine defaults to single-threaded SIMD.
Treat these short-run means as directional. Repeat on the deployment hardware before
selecting a parallel strategy. [Parity tests](../src/SealVector.Tests/Search/SimdTests.cs)
compare all three metrics at widths from 1 through 1,536, including non-aligned tails.

## 05–06 · Index and storage tradeoffs

Each local run warms each query once and times five passes. Build time is one construction
and can include first-use JIT overhead. Build allocations in the [raw output](study.txt)
are cumulative managed allocations on the current thread. Payload bytes exclude metadata,
graph objects, managed headers, tombstones and temporary buffers. The second corpus uses
1,000 synthetic player feature vectors, 64 dimensions and 50 independently generated
queries, seed 101. HNSW labels give M / efConstruction / efSearch.

| Strategy | Team recall | Player recall | Player p50 | Player p95 | Player build or update |
| --- | ---: | ---: | ---: | ---: | ---: |
| Flat | 100% | 100% | 36.7 µs | 66.6 µs | 0.120 ms |
| IVF 1 of 8 | 41.25% | 31.2% | 7.2 µs | 8.5 µs | 4.548 ms |
| IVF 2 of 8 | 67.5% | 49.2% | 12.9 µs | 24.7 µs | 4.527 ms |
| IVF 8 of 8 | 100% | 100% | 48.0 µs | 140.5 µs | 4.965 ms |
| HNSW 4/24/8 | 98.75% | 18.8% | 15.4 µs | 25.1 µs | 41.738 ms |
| HNSW 4/24/32 | 100% | 44.0% | 38.1 µs | 65.0 µs | 34.251 ms |
| HNSW 12/24/32 | 100% | 88.8% | 65.4 µs | 188.6 µs | 54.591 ms |
| HNSW 12/64/32 | 100% | 91.2% | 64.0 µs | 102.2 µs | 117.445 ms |
| Same graph after reinserting every fifth row | 100% | 90.0% | 73.9 µs | 123.1 µs | 28.156 ms |
| Rebuilt graph | 100% | 91.2% | 59.7 µs | 86.1 µs | 104.131 ms |

IVF list sizes ranged from 1 to 7 teams, and 88 to 148 players. Scanning every list
restored exact recall at added routing cost. The graph's narrow search missed most
neighbors on the random corpus. Extra edges and a wider frontier raised recall, while
the exact scan remained competitive. Reassess on a larger natural dataset.

| Packed scan | Player bytes | Recall | p50 | p95 |
| --- | ---: | ---: | ---: | ---: |
| Float32 | 256,000 | 100% | 46.2 µs | 86.6 µs |
| Half | 128,000 | 100% | 152.2 µs | 242.0 µs |
| Int8 with row peak | 68,000 | 99.2% | 82.3 µs | 117.0 µs |

Int8 saved 73.4% of coordinate storage at the cost of two lost neighbor slots across
50 queries. Half matched all neighbors but was slower to decode. All three packed
formats recovered the team top fives. PCA preserved only 62.5% of the teams' original
Euclidean top five and 1.06% for synthetic players, excluding self. Use the plot for
exploration and the original vectors for decisions.

![Interactive comparison using stored team vectors as queries](benchmarks.png)

The browser view uses up to 32 stored vectors as queries, including self. Its timings
and recalls can differ from the held-out console experiment.

## 07–10 · Identity, AI review, language and context

- Normalized Levenshtein put the correct team first on 11/14 and in the top five on
  13/14. For Man Utd its first choice was Atlanta United. The unweighted sum of lexical
  similarity and cosine reached 12/14 and 14/14 at small 256. Cosine alone reached
  13/14 and 14/14. Forcing a first choice would link both unmatched inputs incorrectly.
- Four confirmed aliases passed every mandatory attribute. Rule-only precision was 4/4
  with 12/16 deferred. Eleven unresolved cases had at least one compatible candidate.
  The live GPT-4.1 mini reviewer accepted ten more correctly and deferred Northport Comets.
  United lacked attributes and never went to review. Overall precision was 14/14 accepted,
  with two deferrals, zero false links on the two absent cases and 12.5% left for human
  handling. The samples are too few to claim production precision.
- The sequential review phase took 12.18 seconds, with 1,165 input and 16 output tokens.
  At [GPT-4.1 mini standard pricing](https://developers.openai.com/api/docs/models/gpt-4.1-mini)
  of $0.40 and $1.60 per million respectively, the incremental estimate is $0.0004916,
  about $0.0307 per 1,000 incoming records at the observed review rate. This excludes
  embedding charges. The rule-only path used no chat tokens.
- English names against Russian candidates reached 13/24 at rank one and 17/24 in the top
  five. Reversing the direction reached 21/24 and 23/24. Sheffield United was confused
  with Newcastle United in reverse. This language check used small 256 only.
- Appending the incoming and reference attributes in a fixed order raised rank-one
  accuracy from 13/14 to 14/14. The bare Manchester United women's record explains
  the gain. This is one improvement on a tiny sample, with no calibrated confidence score.

**Next experiment.** Hold out a larger set of real provider aliases, incomplete attributes,
near duplicates and missing clubs. Measure precision separately from retrieval recall.
Calibrate any proposed threshold on a separate development split before testing it.
