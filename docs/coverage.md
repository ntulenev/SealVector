# Branch coverage review for v1.4.13

The Release test suite covered **812 of 820 branches (99.02%)** across eight libraries,
the Playground and Sports. All ten assemblies exceeded 95% individually. CI checks the
aggregate against 95% using the raw counts. The [coverage settings](../build/coverage.runsettings)
and assembly list stayed the same throughout this review.

| Local Release suite | v1.4.7 | v1.4.13 |
| --- | ---: | ---: |
| .NET tests passed | 104 | 190 |
| Branches covered | 685 / 780 | 812 / 820 |
| Reported branch coverage | 87.82% | 99.02% |
| Reported line coverage | 97.53% | 99.25% |

## What changed

| Regression case | Expected behavior |
| --- | --- |
| [Damaged snapshots](../src/SealVector.Tests/Snapshots/SnapshotIntegrityTests.cs) | A missing position on the first row fails the load. Duplicate edges, isolated base vertices and links to nonexistent layers cause a rebuild from the saved vectors. |
| [Identical team vectors](../src/SealVector.Tests/Search/IvfTests.cs) | With partition sizes 2, 0 and 1, two probes can still reach all three clubs. |
| [Invalid captured data](../src/SealVector.Tests/Playground/FixtureTests.cs) | Reject incomplete captures and ambiguous case-insensitive labels. Resolve missing vectors before creating collections. |
| [HTTP error handling](../src/SealVector.Tests/Playground/ApiBoundaryTests.cs) | Conflicts and missing records preserve the catalog. The SDK rejects a successful response with a null payload for list, get and search. |
| [Sports identities](../src/SealVector.Tests/Sports/IdentityTests.cs) | Two punctuation-only labels cannot confirm a team. Blank normalized names carry zero lexical similarity and skip chat. |
| [Experiment inputs](../src/SealVector.Tests/Sports/CorpusTests.cs) | Reject empty query sets, incomplete squads, duplicate keys and unknown player assignments before running a study. |

## Eight uncovered branches

| Count | Location | Review |
| ---: | --- | --- |
| 4 | HNSW and IVF restoration | The binary reader sizes the vertex array, partition array and centroid buffers from the validated snapshot. It also bounds graph degree before passing data to the model. The model repeats these checks to protect other internal callers. |
| 1 | HNSW level selection | The deterministic test data never reaches the hard limit of 32 consecutive promotions. Invalid persisted levels are tested separately. |
| 1 | SIMD dispatch | The normal run uses a machine with hardware acceleration. A separate run with intrinsics disabled passed all eight flat and SIMD tests. |
| 1 | Study replay | The in-process study test refreshes translations using an offline double. The separate CLI run reads the bundled extra batch and exercises the program entry point. |
| 1 | Live refresh | The runner rejects incompatible plans before starting work. The private refresh method also checks that a provider exists. |

The CLI shutdown handler remains outside the measured tests. Runner cancellation is tested
directly. The CLI and hardware fallback checks run in separate processes and their hits are
excluded from the figure above.

Follow the [verification commands](api.md#verification) for the full suite. To repeat the
scalar check in a fresh PowerShell process after the Release build, run

```powershell
$env:DOTNET_EnableHWIntrinsic = '0'
dotnet test src/SealVector.Tests -c Release --no-build --filter "FullyQualifiedName~SimdTests|FullyQualifiedName~FlatTests"
```
