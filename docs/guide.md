# From a team name to a neighbor

## 1. Start with pencil and paper

Take a query **q = (1, 0)** and four fictional scouting profiles.

| Team | Vector | Dot product | Cosine | Euclidean distance |
| --- | --- | ---: | ---: | ---: |
| United | (1, 0) | 1 | 1 | 0 |
| Leeds | (3, 4) | 3 | 0.6 | √20 |
| City | (0, 1) | 0 | 0 | √2 |
| Rovers | (−1, 0) | −1 | −1 | 2 |

Leeds has length five. Its dot product with q is three, so the cosine is 3/5.
Euclidean distance compares (3−1, 4−0) with the origin. Dot product puts Leeds first.
Cosine puts United first and Leeds second. Euclidean places City second.

For a zero vector, cosine has an undefined denominator. The engine rejects this input.
Dot product and Euclidean accept zero. All three require finite coordinates, equal
positive width and a valid metric. The scalar implementation widens coordinates before
multiplication. SIMD widens each pack to two double-precision vectors and handles the tail
with scalar arithmetic. Different reduction orders can affect nearly tied scores.

See [the reference implementation](../src/SealVector.Models/Search/VectorMath.cs),
[SIMD](../src/SealVector.Models/Search/SimdMath.cs) and [the hand-calculated tests](../src/SealVector.Tests/Search/FlatTests.cs).

## 2. Maintain the best two

For cosine, visit City, Rovers, Leeds and United in that order. Keep the **worst retained**
element at the root of a min-heap. After two visits the root is Rovers (−1).
Leeds (0.6) replaces it and the new root is City (0). United (1) displaces City.
Draining the heap into an array from the end produces United followed by Leeds.

[TopK](../src/SealVector.Models/Search/TopK.cs) compares signed quality and then ordinal ID.
A smaller ID wins a tie. Euclidean quality uses negative distance internally and the API
returns positive distances. Flat scans every eligible vector, taking O(ND + N log K)
time and O(K) extra candidate memory. The tests compare the heap to a full sort for
all three metrics, including duplicate scores and K larger than the collection.

## 3. Lose a real neighbor

Use the one-dimensional player feature values **0, 4, 6, 10** with Euclidean distance.
K-Means starts with seeds 0 and 10. Assignments split into {0, 4} and {6, 10}.
The updated means are 2 and 8. Assignments have stabilized.

For **q = 4.9**, the nearest centroid is 2. One probe gives 4 and 0, at distances 0.9 and 4.9.
The point 6 is just 1.1 away. A second probe retrieves it, restoring the exact top two.
Run `dotnet test src/SealVector.Tests --filter FullyQualifiedName~IvfTests`.

[IVF](../src/SealVector.Models/Search/IvfIndex.cs) uses evenly spaced initial rows,
at most 24 Lloyd passes and Euclidean routing for every ranking metric. Empty clusters retain
their old centers. Each probed list is scored in the requested metric. Scanning every list
recovers Flat results. Writes invalidate the partitioning. The next search trains it lazily,
or call `Rebuild()` to move that cost outside the query path.

## 4. Navigate the graph

[HNSW](../src/SealVector.Models/Search/HnswIndex.cs) gives each inserted player a random height
from a fixed seed. Each extra layer has probability 1/M. Imagine a top layer containing 0
and 10 and a lower layer linking 0, 4, 6 and 10. From 10 the query 4.9 moves to 0 at the
top, then reaches 4 at the base. Keeping alternative candidates lets it also explore 6.

The upper layers descend greedily. Each insertion searches a bounded frontier, links
the new row to up to M nearest active candidates, adds reciprocal links and prunes long
edges. Base-layer degree targets 2M, upper layers M. This teaching version uses nearest-first
selection. Graph reachability and recall depend on insertion order and data distribution.

- **M** controls connectivity and memory.
- **efConstruction** controls how many candidates compete during insertion.
- **efSearch** controls the search frontier and is raised to at least K.

Replaced or removed nodes remain traversable as tombstones. Searches exclude them from
results. When filtering or graph reachability leaves fewer than K usable rows, HNSW retries
a filtered exhaustive scan. A full but imperfect shortlist can still miss a better result.
Rebuild to compact tombstones. Snapshot graphs are built from active rows only.

## 5. Separate retrieval from identity

The text provider sends a model name, requested width, float encoding and a batch of labels.
It reconstructs order by response index, rejects missing or duplicate indices, checks width
and finite nonzero output, and records the reported input tokens. The collection supplies the
same vector space for writes and queries. Changing models requires re-embedding both sides,
even at the same width. For raw vectors, provenance is the caller's responsibility.

The sports experiment keeps gold IDs separate from the decision logic. It checks normalized
names and a fixed alias table against sport, country, gender and age. If a field is missing,
automatic confirmation stops. For the optional live review, only compatible candidates from
the five highest scores are sent to the reviewer. An unknown ID or abstention leaves the input
unlinked. The demo never promotes an AI answer into the confirmed alias table.

**Counterexample.** The incoming label “Manchester United” with gender Women has a perfect
name match to the men's club. At 256 dimensions the correct squad is third. The gender check
excludes the apparent winner. A nearest-neighbor system alone cannot tell whether “Northport
Comets” is absent from the reference set.

## 6. Inspect compression and projection

[PackedIndex](../src/SealVector.Models/Analysis/PackedIndex.cs) keeps Float32, Half or signed bytes
in one buffer and reuses a single decode array per query. A row with peak absolute value 8
maps 8 to 127, 0 to 0 and −8 to −127. Each Int8 row stores the peak as four extra bytes.
For 256 coordinates that is 260 bytes instead of 1,024. Lossy conversion may reorder neighbors.
Half values outside finite range and vectors reduced to zero for cosine are rejected.

[Projection](../src/SealVector.Models/Analysis/Projection.cs) centers coordinates and applies power
iteration to the implicit covariance matrix. The second direction has its component along
the first removed. A line has no second component. Select any plotted point to inspect
full-width neighbors. The [report](results.md) measures the distortion.

![Team projection and original-space nearest neighbors](explorer.png)
