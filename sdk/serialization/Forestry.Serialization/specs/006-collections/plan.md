# Implementation Plan: Collections

**Branch**: `serialization-006-collections` | **Date**: 2026-12-01 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/006-collections/spec.md` (GitHub issue #141),
constitution 5.0.0.

## Summary

Collecting moves into Forestry.Serialization, with its lifetime decided by the deserialize
enumeration. Every telemetry gets a `TelemetryEnumeration` (a `PipelineMessage`-like state with a
property bag, ended by the enumerator: completed when the source is read, abandoned on any other end).
New `Serialize`/`SerializeAsync` overloads without an output write each telemetry into the open
collection for its type and partition key, through a `MonitoringCollectionStream` over a
`CollectionStore` (memory or file); full collections are sealed and held. When the enumeration
completes, all its collections become ready and are handed, one at a time, to a `CollectionHandler`
(synchronous and asynchronous methods; keeps by default) as `SealedCollection` handles that own the
stored bytes; any other end deletes them all. The file store keeps states as folders so recovery after
a crash hands on only completed documents. JSON Lines gets gzip. The masked StanForD samples make the
working example. Decisions: [research.md](research.md) R68-R80.

## Technical Context

**Language/Version**: C# on .NET 10 (`RequiredTargetFrameworks`, A0)

**Primary Dependencies**: Base class library only (A1): `System.IO`, `System.IO.Compression`
(`GZipStream`, in the JSON Lines package). No System.ClientModel, no Forestry.Core.

**Storage**: Collection stores: memory (tests) and file system folders (`open/`, `sealed/`, `ready/`,
`kept/`), state changes by rename within one volume.

**Testing**: xUnit, test shells before code per story (C4), Arrange/Act/Assert comments and local
documents (A4).
- Core: lifetime, refusals, limits, partitions, stores, handler and recovery through the string test
  format and `TelemetryEnumeration.Begin()` (C3); file store tests in a temporary folder per test.
- XML: the real enumerators end the enumeration (completed, exception, `break`, cancellation; sync and
  async).
- JSON Lines: gzip and format.
- StanForD: masked samples into JSON Lines collections; real documents with `[RealDocumentFact]`.

**Target Platform**: Any .NET 10 runtime (library)

**Project Type**: Library: the core package, two format packages (XML for tests only, JSON Lines),
one consumer (Forestry.StanForD, tests only)

**Performance Goals**: No allocation per telemetry for collecting beyond a dictionary lookup on
(type, partition key); one pooled buffer per call as today. No performance gate (C6: the example
first).

**Constraints**:
- C0: the core references no format; JSON Lines adds its gzip through the options hook.
- C8 (5.0.0): no state in a serialize call or the options; state in the enumeration.
- A5: no output names in core: `CollectionFormat` values come from the format package.
- Every package builds and its tests pass at every commit; `TreatWarningsAsErrors`; XML docs (D0).
- Never a real StanForD document or identifier in the repository (masked samples only).

**Scale/Scope**: Six stories, 23 functional requirements. Roughly 14 new source files in
Forestry.Serialization (`Collecting/`), changes to `Telemetry`, `TelemetryBuilder`, both enumerators,
`SerializeOptions`, `MonitoringCollectionStream`, `TelemetrySerialization`; 2 files in JSON Lines;
tests in four projects; four READMEs and two CHANGELOGs.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Rule | Check | Status |
|---|---|---|
| C0 Format-agnostic | Core gains collecting with no format reference; gzip and format names via JSON Lines' override (R75) | Pass |
| C1 Partial deserialization | Reading unchanged; the enumeration state holds no telemetries | Pass |
| C2 Single pass | Unchanged | Pass |
| C3 Tested through a real format | Collecting in core tested through the string test format and explicit enumerations; real enumerator ends in XML tests; gzip in JSON Lines tests (R79) | Pass |
| C4 Test-first | Shells per story, review gate before code (tasks) | Pass |
| C5 Design ownership | R68-R80 are proposals until confirmed (T001) | Pass |
| C6 Working example first | US6 StanForD example before any performance work; none planned | Pass |
| C7 Flat telemetries | Unchanged | Pass |
| C8 Streaming writes (5.0.0) | Each telemetry written forward to its collection; state in `TelemetryEnumeration`; never sends; memory test (R79) | Pass |
| D0 Documentation | README how-to, JSON Lines Compression, CHANGELOGs, XML docs (R78) | Pass |
| S0 Developer-chosen types | Unchanged; collecting creates no telemetry | Pass |
| S1 Fail fast | Refusals before writing (R77); partition keys validated (R76) | Pass |
| A1 No third-party packages | BCL only | Pass |
| A5 No output names in core | Formats name extensions and media types | Pass |

Re-checked after Phase 1 design: no change.

## Project Structure

### Documentation (this feature)

```text
specs/006-collections/
├── plan.md
├── research.md            # R68-R80
├── data-model.md
├── quickstart.md
├── contracts/
│   └── public-api.md
├── checklists/
│   └── requirements.md
└── tasks.md               # /speckit-tasks
```

### Source Code

```text
sdk/serialization/Forestry.Serialization/
├── src/
│   ├── Telemetry.cs                          # + Enumeration
│   ├── Reading/
│   │   ├── TelemetryBuilder.cs               # creates TelemetryEnumeration, sets it on each telemetry
│   │   ├── FormatTelemetryEnumerator.cs      # Complete at end, Abandon on early Dispose
│   │   └── FormatTelemetryAsyncEnumerator.cs # same, asynchronously
│   ├── Collecting/                           # new
│   │   ├── TelemetryEnumeration.cs
│   │   ├── TelemetryEnumerationState.cs
│   │   ├── CollectingOptions.cs
│   │   ├── CollectionKey.cs
│   │   ├── CollectionFormat.cs
│   │   ├── CollectionStore.cs
│   │   ├── MemoryCollectionStore.cs
│   │   ├── FileCollectionStore.cs
│   │   ├── CollectionHandler.cs
│   │   ├── SealedCollection.cs
│   │   ├── Collector.cs                      # internal
│   │   └── Collection.cs                     # internal
│   ├── Serialization/
│   │   ├── SerializeOptions.cs               # + Collecting, CreateCollectionStream, CollectionFormat
│   │   └── TelemetrySerialization.Collect.cs # the four overloads without an output
│   └── Writing/MonitoringCollectionStream.cs # + PendingBytes
├── test/
│   ├── CollectingLifetimeTests.cs            # US1, US5
│   ├── CollectingAbandonTests.cs             # US2 (explicit enumerations)
│   ├── CollectionHandlerTests.cs             # US3
│   ├── FileCollectionStoreTests.cs           # US4
│   ├── CollectingMemoryTests.cs              # SC-004
│   └── Fixtures/RecordingCollectionHandler.cs
├── README.md, CHANGELOG.md
sdk/serialization/Forestry.Serialization.Xml/test/EnumerationEndTests.cs      # US2, real enumerators
sdk/serialization/Forestry.Serialization.JsonLines/
├── src/SerializeJsonLinesOptions.cs, src/JsonLinesCompression.cs            # US6
├── test/JsonLinesCollectingTests.cs
├── README.md, CHANGELOG.md
sdk/stanford/Forestry.StanForD/test/CollectingSamplesTests.cs                 # US6
README.md (root), sdk/parquet/Forestry.Parquet/README.md,
sdk/stanford/Forestry.StanForD.Harvesting/README.md                           # chunk → collection
```

**Structure Decision**: Collecting lives in a `Collecting` folder and namespace of Forestry.Serialization
beside `Reading` and `Writing`; nothing new in Forestry.Core or a new package (spec, Clarifications).

## Complexity Tracking

No constitution violations to justify. The one notable addition is a public property bag on
`TelemetryEnumeration` used only by collecting today (R68): kept because the developer's model is a
`PipelineMessage`, and later document-level features (identity, diagnostics) need a place.
