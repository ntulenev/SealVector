; 2.5.0 extends SV020 to adapter types in Logic signatures and SV009/SV017 to experiment services.
; 2.4.0 tracks the seed source, catalog initialization and embedding router in SV009 and SV017.
; 2.3.0 tracks the infrastructure implementation of ISportsStore in SV009 and SV017.
; 2.2.0 applies SV014 and SV020 to Playground.Logic and tracks the runner and review policy in SV009 and SV017.
; 2.1.0 extends SV018 to Playground.Models and Playground.Abstractions.
; 2.1.0 updates SV009 and SV017 for the extracted seed, replay and experiment ports.
; 2.0.0 updates service, transport and application contract checks for project-based namespaces.
; 1.16.1 fixes constructor-local reassignment tracking and SV009/SV017 for ServiceDescriptor factories.
; 1.15.1 extends SV014 to retained service buffers and SV018 to JSON attributes on domain types.
; 1.15.1 extends SV020 to sports adapters and SV022 to require approved application interfaces.
; 1.13.1 extends SV001 and SV002 to public and internal members on types of every visibility.
; 1.12.3 extends SV003 to every paired XML documentation tag, including short summaries and parameters.
; 1.10.0 extends SV017 and SV020 to shared team resolution and roster workflows.
; 1.4.6 extends SV017 to the sports replay store in consumer assemblies.
; 1.2.0 extends SV017 to cross-project services and SV020 to service lookup inside workflows.
; 1.2.0 extends SV018 to binary codecs and domain assemblies and SV020 to application and sports workflows.

## Release 1.18.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
SV024 | Repository | Error | Require exactly one xUnit test category

## Release 1.15.1

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
SV023 | Repository | Error | Restrict SDK JSON calls to wire payloads

## Release 1.13.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
SV022 | Repository | Error | Keep storage and embedding adapters behind services in Playground routes

## Release 1.1.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
SV011 | Repository | Error | Suffix asynchronous operations
SV012 | Repository | Error | Guard required arguments
SV013 | Repository | Error | Inject the service contract
SV014 | Repository | Error | Narrow mutable collection contracts
SV015 | Repository | Error | Name repeated JSON fields
SV016 | Repository | Error | Reserve partial for generated declarations
SV017 | Repository | Error | Use the registered service
SV018 | Repository | Error | Keep infrastructure outside models
SV019 | Repository | Error | Name diagnostic codes
SV020 | Repository | Error | Keep I/O out of workflow code
SV021 | Repository | Error | Cancel the underlying asynchronous read

## Release 0.1.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
SV001 | Repository | Error | Document the declaration
SV002 | Repository | Error | Document each parameter
SV003 | Repository | Error | Align and wrap XML documentation
SV004 | Repository | Error | Bind configuration at composition
SV005 | Repository | Error | Require a configured logger
SV006 | Repository | Error | Place fields last
SV007 | Repository | Error | Name a behavioral literal
SV008 | Repository | Error | Declare one type per file
SV009 | Repository | Error | Use an interface for services
SV010 | Repository | Error | Wrap long C# lines
