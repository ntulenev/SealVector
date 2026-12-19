# HNSW connectivity and search budgets

A player could choose four neighbors and still have no incoming edge after all
four pruned their lists. On 10,000 synthetic players, following every reachable
edge from the normal search entry found only **9,721**. After the change it
found **10,000**. This explains part of the recall loss.

[GraphNode.Join](../src/SealVector.Models/Search/GraphNode.cs) inserts each new
vertex into a directed cycle on layer zero. If the nearest player A points to B
in slot zero, the next signing C changes the path to A → C → B. The remaining
slots still compete by proximity. Upper layers retain normal nearest-first
pruning. The base degree stays within 2M, deleted vertices remain traversable
and a rebuild removes them. Snapshots preserve edge order. Rebuild an older
index to establish the cycle on all its existing nodes.

## What changes recall

Each row measures 100 held-out 512-dimensional queries against 10,000 players,
with five exact neighbors per query. Search width controls how many candidates
survive each walk. A wider search costs more per request. More links and a wider
construction search cost more at build time.

| M | Construction | Search | Before | After | FAISS | After p95 |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 4 | 16 | 32 | 3.8% | 4.4% | 4.8% | 0.19 ms |
| 4 | 16 | 512 | 40.0% | 37.8% | 35.0% | 1.62 ms |
| 12 | 64 | 32 | 16.8% | 19.6% | 18.2% | 1.32 ms |
| 12 | 64 | 512 | 88.4% | 89.6% | 86.2% | 7.15 ms |
| 24 | 128 | 128 | 69.4% | 70.8% | 73.6% | 5.45 ms |
| 24 | 128 | 512 | 98.2% | 98.2% | 99.2% | 12.95 ms |

```mermaid
xychart-beta
    title "Recall at five for M 24 and construction width 128"
    x-axis "Search width" [8, 32, 128, 512]
    y-axis "Recall (%)" 0 --> 100
    line [11.4, 33, 70.8, 98.2]
    line [12.6, 34.4, 73.6, 99.2]
```

The first line is SealVector, the second is FAISS. The cycle trades one
proximity link for reachability. Some narrow searches get worse. The largest
improvement comes from the search budget. For 24 teams and 15 captured OpenAI
query labels, the new graph found all 75 reference neighbors at M 4, construction
16 and search 32. This small corpus fits within that search width. Use Flat for
the demo and measure with representative held-out queries before tuning a graph.

## One million players

The [stress run](benchmarks/after-stress.csv) used 256 features and the same narrow
M 4, construction 16 graph as the original scale study. An exhaustive walk reached
1,000,000 vertices. At width 32, recall fell from 2/500 to 1/500. At width 512 it
was still only 10/500. Reachability cannot compensate for a small search budget on
this workload. Use `--graph stress` to reproduce this memory-intensive run.

## Reproduce the comparison

Run from the root with .NET 10. The optional Python reference used CPython 3.12,
faiss-cpu 1.16.1 and NumPy 2.5.5. The graph runner writes the exact float32
inputs to ignored files in `artifacts`. No provider requests are needed.

```sh
dotnet run -c Release --project src/SealVector.Benchmarks -- --graph sports
dotnet run -c Release --project src/SealVector.Benchmarks -- --graph medium
python -m pip install faiss-cpu==1.16.1 numpy==2.5.5
python build/faiss-reference.py
```

The sports input takes the first 24 team vectors and the final 15 query labels
from the compact replay. The synthetic input uses seed 101 and independent uniform
coordinates as in the [scale study](reliability.md). Each engine computes its own
exact baseline. SealVector uses widened cosine arithmetic. FAISS uses normalized
float32 inner products and one OpenMP thread. The two graph builders select and
order neighbors differently. Both time individual queries after five warmups.
SealVector measures the graph probe directly, without the collection's fallback.
A separate full-width probe measures reachability. These are single runs on a
shared Windows development machine. Compare trends across widths, especially
when interpreting small timing differences.

Raw data for synthetic players [before](benchmarks/before-medium.csv) and
[after](benchmarks/after-medium.csv), captured labels [before](benchmarks/before-sports.csv)
and [after](benchmarks/after-sports.csv), and [FAISS](benchmarks/faiss.csv).
The before run used the same benchmark harness with the v1.7.0 engine.
