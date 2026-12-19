"""Run with the binary inputs written by SealVector.Benchmarks --graph from the repository root."""
import csv
import sys
import time
from pathlib import Path

import faiss
import numpy as np


def compare(dataset, output):
    with Path(f"artifacts/{dataset}.bin").open("rb") as source:
        count, queries, width = map(int, np.fromfile(source, "<i4", 3))
        vectors = np.fromfile(source, "<f4").reshape(count + queries, width)
    faiss.normalize_L2(vectors)
    players, held_out = vectors[:count], vectors[count:]
    flat = faiss.IndexFlatIP(width)
    flat.add(players)
    k = 5
    truth = flat.search(held_out, k)[1]
    for degree, construction in [(4, 16), (12, 64), (24, 128)]:
        graph = faiss.IndexHNSWFlat(width, degree, faiss.METRIC_INNER_PRODUCT)
        graph.hnsw.efConstruction = construction
        start = time.perf_counter()
        graph.add(players)
        build_ms = (time.perf_counter() - start) * 1000
        for search in (8, 32, 128, 512):
            graph.hnsw.efSearch = search
            for query in held_out[:5]:
                graph.search(query[None], k)
            times, hits = [], 0
            for query, expected in zip(held_out, truth):
                start = time.perf_counter()
                ids = graph.search(query[None], k)[1][0]
                times.append((time.perf_counter() - start) * 1000)
                hits += len(set(ids) & set(expected))
            median, tail = np.percentile(times, [50, 95], method="inverted_cdf")
            output.writerow([dataset, degree, construction, search, f"{hits / truth.size:.4f}",
                             f"{median:.4f}", f"{tail:.4f}", f"{build_ms:.2f}"])


if __name__ == "__main__":
    faiss.omp_set_num_threads(1)
    writer = csv.writer(sys.stdout, lineterminator="\n")
    writer.writerow("dataset m construction search recallAt5 p50Ms p95Ms buildMs".split())
    for name in ("sports", "medium"):
        compare(name, writer)
