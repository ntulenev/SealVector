# Branch coverage

## Release 2.5

The 287 runtime tests cover 2,579 of 2,579 lines and 1,025 of 1,026 branches on the default
hardware path. Repeating eight arithmetic and flat search tests with intrinsics disabled covers
the remaining scalar branch. The [measurement script](../build/measure-coverage.ps1) merges
the runs without counting the repeated tests twice.

The unit suite measures each production assembly separately. In `Playground.Logic`, the tests
exercise all 266 lines, 76 branches and 28 methods. The evaluation cases include ambiguous
first-place candidates, provider buffer reuse and mismatched query counts. Storage tests
check that a corrupt local replay cannot silently fall back to bundled data.

## Release 1.12

The normal suite exercises 939 of 940 branches. Running the arithmetic cases again
with hardware intrinsics disabled covers the scalar path and brings the combined total
to 940 of 940. The scope includes the shared Resolution library. CI now enforces 100%
combined branch coverage. The [verification commands](api.md#verification) reproduce it.

## Branch coverage review for v1.4.17

The combined Release report covers **826 of 826 branches and 1,760 of 1,760 lines** in
eight libraries and two hosts. The [assembly filters](../build/coverage.runsettings) are
unchanged. The test project, analyzer probes, standalone benchmarks and browser tests stay
outside that measurement. That release enforced a 95% branch floor using raw counts.

| Release suite | v1.4.7 | v1.4.13 | v1.4.17 default | v1.4.17 combined |
| --- | ---: | ---: | ---: | ---: |
| Distinct .NET tests passed | 104 | 190 | 198 | 198 |
| Branches covered | 685 / 780 | 812 / 820 | 825 / 826 | 826 / 826 |
| Reported branch coverage | 87.82% | 99.02% | 99.87% | 100% |
| Reported line coverage | 97.53% | 99.25% | 100% | 100% |

## How the eight remaining branches were exercised

**Four index restoration checks.** The binary reader constructs arrays with the expected
sizes and bounds the degree before the model sees the cache. [IndexRestoreTests](../src/SealVector.Tests/Search/IndexRestoreTests.cs)
use the internal export and restore operations directly. Each source graph or partition set
is valid for its original index. A different roster size, graph degree, partition count or
vector width must cause the destination to reject the export and remain searchable.

**One HNSW promotion limit.** [HnswTests](../src/SealVector.Tests/Search/HnswTests.cs)
build a player graph with degree two. With the .NET 10 seeded generator, seed 10999232
gives 35 consecutive promotions after 556 players. The graph stops at level 32. The next
player reaches level three and has identical neighbors in the original and restored graphs.
The internal constructors accept a seed for reproducibility. The production seed stays 371.

**Two sports workflow branches.** The [CLI tests](../src/SealVector.Tests/Sports/CommandLineTests.cs)
run the offline study in an empty directory and verify both directions of the translation
study. They also request shutdown through the host lifetime and verify that the host stops.
The [runner](../src/Playground.Logic/Experiments/ExperimentRunner.cs) checks for a live provider
before reading the dataset and passes it explicitly to each refresh. An offline host
rejects a live plan at that check. The program entry point and shutdown handler now run
inside the measured suite.

**One SIMD fallback.** The [measurement script](../build/measure-coverage.ps1) runs all tests
normally, then repeats the flat and SIMD tests with `DOTNET_EnableHWIntrinsic=0`. That second
process exercises the scalar implementation for full-width vectors. Coverlet merges the
native JSON results using the same binaries and filters. The script checks the assembly list,
line and branch totals, and covered counts. It preserves the normal and merged Cobertura
reports in separate directories. The eight repeated tests count once in the table.

## Reproduce the result

On a SIMD-capable .NET 10 machine, run these commands from the repository root with hardware
intrinsics enabled by default.

```powershell
dotnet build src -c Release
pwsh -File build/measure-coverage.ps1
pwsh -File build/coverage.ps1 -MinimumBranchCoverage 100
```

The last command checks the measured result against 100% locally. Different runtime or
compiler versions can change the number of instrumented branches. Coverage records which
paths ran. It cannot establish that all combinations of inputs produce correct rankings.

## Earlier regression cases

| Regression case | Expected behavior |
| --- | --- |
| [Damaged snapshots](../src/SealVector.Tests/Snapshots/SnapshotIntegrityTests.cs) | A missing position on the first row fails the load. Duplicate edges, isolated base vertices and links to nonexistent layers cause a rebuild from the saved vectors. |
| [Identical team vectors](../src/SealVector.Tests/Search/IvfTests.cs) | With partition sizes 2, 0 and 1, two probes can still reach all three clubs. |
| [Invalid captured data](../src/SealVector.Tests/Playground/FixtureTests.cs) | Reject incomplete captures and ambiguous case-insensitive labels. Resolve missing vectors before creating collections. |
| [HTTP error handling](../src/SealVector.Tests/Playground/ApiBoundaryTests.cs) | Conflicts and missing records preserve the catalog. The SDK rejects a successful response with a null payload for list, get and search. |
| [Sports identities](../src/SealVector.Tests/Sports/IdentityTests.cs) | Two punctuation-only labels cannot confirm a team. Blank normalized names carry zero lexical similarity and skip chat. |
| [Experiment inputs](../src/SealVector.Tests/Sports/CorpusTests.cs) | Reject empty query sets, incomplete squads, duplicate keys and unknown player assignments before running a study. |

See the [verification commands](api.md#verification) for the analyzer, publish and browser checks.
