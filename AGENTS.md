# Working on SealVector

This guide applies to the whole repository, including tools and tests. Use English for code,
documentation, screenshots and commit messages. Use teams, championships and players for examples.

## Before editing

- Follow one user action from the SDK, HTTP route or CLI through the relevant service and its tests.
  Read [the architecture guide](docs/architecture.md) and a neighboring implementation.
- Check [the editor settings](src/.editorconfig), [build defaults](src/Directory.Build.props)
  and [shared targets](src/Directory.Build.targets). Put package versions in
  [Directory.Packages.props](src/Directory.Packages.props). Reference them without versions.
- Preserve the public .NET API, HTTP shapes, CLI flags, configuration keys and defaults, snapshot
  versions and replay formats. Document intentional changes and test existing consumers or old inputs.
- Keep focused changes on separate `feature/*` branches. For a requested release, merge into
  `main` with merge commits, align the package version and annotated `vMAJOR.MINOR.PATCH` tag,
  push the branches and tag, and verify CI. Keep secrets and local caches out of Git.

## Where code belongs

- Group related entities, values and rules by responsibility under `src/SealVector.Models`.
  Match namespaces to project names and folders. Treat public namespace changes as breaking. The domain has no project
  dependencies. Keep contracts in `SealVector.Abstractions` and workflows in `SealVector.Logic`.
  Put snapshot file access and binary codecs in `SealVector.Persistence`. The `SealVector` facade
  owns embedded entry points, the catalog and snapshot entry points.
- Use `VectorIndex` operations for record changes. Give application services `IIndexLookup`
  unless they manage catalog membership. Keep distinct identifiers through every service and
  storage boundary. Convert to text in adapters. Use the shared `SealVector.Resolution.Contracts` roster's typed keys for team,
  championship and player identities. Add negative compiler probes for new ID pairs.
- Match project folders to project names. Use `SealVector.*` for libraries, analyzers and benchmarks
  and `Playground.*` for the demonstration projects. Place demo values and validation in
  `Playground.Models` and seed, replay, experiment and reporting interfaces in `Playground.Abstractions`.
  Reuse shared sports identities from `SealVector.Resolution.Contracts`. Keep CLI flags, JSON records,
  filesystem access and output formatting in the hosts or adapters.
- Check [ProjectBoundaryTests](src/SealVector.Tests/Architecture/ProjectBoundaryTests.cs) before
  adding a dependency. Update the dependency table, tests and rationale together when a boundary changes.
- Parse external input once at the boundary. Use `CollectionName`, `RecordId` and `VectorSpace`
  to preserve identity. Use immutable snapshots for retained state. Give consumers the narrowest
  collection contract they need. Keep index mutations behind operations on the owning type.
- Put HTTP handlers and server payloads in `Playground.Routing`. Inject application interfaces
  and pass domain values. Only services may call catalog and index ports for requests.
  Keep seed data formats and replay adapters in `Playground.Infrastructure`. Put embedding selection
  and catalog initialization in `Playground.Logic`. Pass immutable seed inputs through `ISeedSource`.
  Approve new application ports explicitly in SV022 and `RoutingBoundaryTests`. Keep the SDK and
  server on shared wire payloads. Map SDK results after deserialization. Keep JSON attributes
  outside the domain and inspect nested transport types, including arrays and generic arguments.
- Keep experiment workflows in `Playground.Logic`. Depend on models and interfaces only.
  Inject evaluation, study and optional review through the interfaces in `Playground.Abstractions`.
  Keep provider settings, console output and storage records outside sports workflows. Pass
  typed experiment spaces and use `IExperimentReport` and `ISportsStore`. Translate fixture
  aliases only at replay lookup. Snapshot provider arrays before retaining them in any service.
  Test a provider that reuses its buffer across different teams.
- Keep shared wire records in `SealVector.Transport`, HTTP client logic in `SealVector.Client` and provider
  protocol details in adapters. Routes map and validate inputs, delegate work and translate results.
  Put ranking and matching decisions in the engine or the appropriate application service.
- Pass cancellation to the underlying operation, including reads and provider calls. Distinguish
  missing data from malformed data. Validate supplied vectors before spending tokens and validate
  provider output before writes. Keep model and width consistent across a collection.
- Treat AI answers as untrusted input. Never send expected answers to the reviewer. Reject any ID
  outside the compatible shortlist. Preserve abstention as an explicit outcome.

## Dependencies and configuration

- Inject service interfaces through explicit constructors. Register and resolve by interface, even
  for a single implementation. Construct registered services at composition, in DI callbacks or in
  a dedicated factory returning the interface. Models, requests and results are values.
- Keep DI lookups in the entry point, composition and registration callbacks. Share host setup
  through focused registration methods. Keep each web catalog and replay scoped to one host.
  Test offline, embedding-only and chat-only startup and the identity of shared instances.
  Update cross-project service mappings in [RegistrationRules](src/SealVector.Rules/RegistrationRules.cs)
  when adding a service registered in another assembly.
- Guard required references before use with `ArgumentNullException.ThrowIfNull` or a stronger
  applicable guard. Pass required `ILogger` or `ILogger<T>` explicitly when logging. Guard the
  logger before work or storage, in the receiving constructor for a delegated call.
  Use `GetRequiredService` for manual construction and an explicit test logger in tests.
  Never use optional or nullable loggers, `NullLogger`, `NullLogger<T>` or `NullLoggerFactory`.
- Read environment variables and `IConfiguration`, select sections and bind settings only in each
  host's `Hosting/Composition.cs`. Set `CompositionType` to the fully qualified type. Define each key
  once. Validate every `AddOptions<T>()` registration and chain `ValidateOnStart()`. Require
  `IOptions<T>` in services. Pass typed values to domain code. Respect client and catalog lifetimes.

## C# and XML documentation

- Use UTF-8, LF, four spaces, Allman braces and file-scoped namespaces with usings above them.
  Keep C# lines within `max_line_length` (120 here), including strings, comments and test fixtures.
- Declare one handwritten type per file, including delegates and test helpers. Reserve `partial`
  for generated companions. Prefer `internal` for host details and `sealed` for standalone classes.
- Prefix interfaces with `I`, suffix asynchronous operations with `Async`, use `_camelCase` for
  private fields and `UPPER_SNAKE_CASE` for constant fields. Place constructors, methods and properties
  before constants and fields, including in tests. Preserve field initialization order.
- Name behavioral numbers, characters, protocol keys and diagnostic codes by purpose. Reuse API
  constants and derive related values. Prefer `const` for fixed values and `readonly` for runtime
  values. A named local is enough inside one method. Keep test inputs and expected results literal.
  Name delays, timeouts and cancellation deadlines in tests.
- Outside test projects, document every handwritten type and all declared public and internal members
  regardless of the containing type's visibility. Include constructors, properties, indexers, methods,
  operators, fields, constants, events, interface members and enum values. Write a
  meaningful English `<summary>` or use `<inheritdoc/>` for inherited contracts.
- Supply a nonempty `<param>` for each parameter using its exact declared name, including primary
  constructors. Align `///` with the declaration. Give every paired XML documentation element
  its own opening line, content line or lines, and closing line. This includes short summaries,
  parameters, returns and nested paired tags. Keep self-closing tags such as `<inheritdoc/>`
  and `<see cref="..."/>` intact. See [the SV003 example](docs/architecture.md#xml-documentation-layout).

## Verification

- Pair each production project with a matching `*.Tests` project in the solution. Cover each
  executable type, constructor and public operation, including validation and failure paths.
  Set exactly one xUnit Category trait on each class or test method (Unit, Integration
  or Architecture). Mark real filesystem round trips and HTTP host tests as Integration. After a Release
  build run `pwsh -File build/unit-coverage.ps1` and review the uncovered methods. Maintain at
  least 90% unit line and branch coverage per assembly and the separate combined runtime gate.
- Cover success and failure through the affected entry point. Use typed doubles, malformed responses,
  and offline fixtures. Compare approximate results to a flat scan. Verify a failed import leaves
  the collection unchanged. Keep real API access explicit and separate from CI.
- Run the [verification commands](docs/api.md#verification) from the repository root. Check any
  regenerated screenshots before committing. Report results and anything that could not run.
- Fix diagnostics at their source. When changing a rule, add passing and failing cases to
  [verify-rules.ps1](build/verify-rules.ps1) and update the
  [diagnostic reference](docs/architecture.md#roslyn-diagnostics) and analyzer release file.
  Exclude generated code. Keep XML documentation enabled centrally and the `IsTestProject=true`
  exemption in the shared targets after project properties are evaluated.
