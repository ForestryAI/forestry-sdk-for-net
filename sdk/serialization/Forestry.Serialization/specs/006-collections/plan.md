# Implementation Plan: Collections

**Branch**: `serialization-006-collections` | **Date**: 2026-12-01 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/006-collections/spec.md` (GitHub issue #141),
constitution 5.0.0. Reworked 2026-12-01 after the review of the acceptance scenarios.

## Summary

Collecting moves into Forestry.Serialization, with its lifetime decided by the deserialize
enumeration. Every telemetry gets a `TelemetryEnumeration` (a `PipelineMessage`-like state with named,
typed values, ended by the enumerator: completed when the source is read, abandoned on any other end).
New `Serialize`/`SerializeAsync` overloads without an output put each telemetry in a group chosen by a
`TelemetryCollectionGrouping` (`Any` or `FromType` built in, custom ones for members, e.g. a client's
partitions) and write it into the group's open `TelemetryCollection`, created by a `TelemetryCollectionFactory` (memory
or file) with a buffer, through a `TelemetryCollectionStream`; full collections are sealed and kept in
the document's `TelemetryCollectionSet` set in the enumeration. When the enumeration completes, the set is marked
ready and handed, once, to a `TelemetryCollectionHandler` (synchronous and asynchronous methods; keeps by
default), which owns the collections; any other end deletes them all. The file factory keeps a
document's collections in one folder (`pending/` → `ready/` with a manifest → `kept/`) so recovery
after a crash hands on only completed documents, as sets. Formats choose the default grouping and may
declare one schema per output (Parquet later); JSON Lines gets gzip. The masked StanForD samples make
the working example. Decisions: [research.md](research.md) R68-R83.

## Technical Context

**Language/Version**: C# on .NET 10 (`RequiredTargetFrameworks`, A0)

**Primary Dependencies**: Base class library only (A1): `System.IO`, `System.Text.Json` (the file
factory's manifest), `System.IO.Compression` (`GZipStream`, in the JSON Lines package). No
System.ClientModel, no Forestry.Core.

**Storage**: Collection factories: memory (tests) and file system folders (`pending/`, `ready/`,
`kept/`, one folder per document), state changes by rename within one volume.

**Testing**: xUnit, test shells before code per story (C4), Arrange/Act/Assert comments and local
documents (A4).
- Core: lifetime, groupings and groups, refusals, limits, factories, handler and recovery through the
  string test format and `TelemetryEnumeration.Begin()` (C3); file factory tests in a temporary folder
  per test.
- XML: the real enumerators end the enumeration (completed, exception, `break`, cancellation; sync and
  async).
- JSON Lines: gzip, format, a mixed collection read back.
- StanForD: masked samples into JSON Lines collections (`Any` and `FromType`); real documents with
  `[RealDocumentFact]`.

**Target Platform**: Any .NET 10 runtime (library)

**Project Type**: Library: the core package, two format packages (XML for tests only, JSON Lines),
one consumer (Forestry.StanForD, tests only)

**Performance Goals**: Per telemetry, collecting adds one grouping call and one dictionary lookup on
the group; `Any` and `FromType` return cached groups (no allocation). One pooled buffer per call as
today. No performance gate (C6: the example first).

**Constraints**:
- C0: the core references no format; formats add theirs through the options hooks.
- C8 (5.0.0): no state in a serialize call or the options; state in the enumeration.
- A5: no output names in core: `TelemetryCollectionFormat` values come from the format package.
- The package defines no partitions (developer): groups with holes from a client's interpolated key, nothing more.
- Every package builds and its tests pass at every commit; `TreatWarningsAsErrors`; XML docs (D0).
- Never a real StanForD document or identifier in the repository (masked samples only).

**Scale/Scope**: Six stories, 26 functional requirements. Roughly 16 new source files in
Forestry.Serialization (`Collecting/`), changes to `Telemetry`, `TelemetryBuilder`, both enumerators,
`SerializeOptions`, `TelemetryCollectionStream`, `TelemetrySerialization`; 2 files in JSON Lines;
tests in four projects; four READMEs and two CHANGELOGs.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Rule | Check | Status |
|---|---|---|
| C0 Format-agnostic | Core gains collecting with no format reference; grouping default, schema rule, gzip and format names via the format's overrides (R76) | Pass |
| C1 Partial deserialization | Reading unchanged; the enumeration state holds no telemetries | Pass |
| C2 Single pass | Unchanged | Pass |
| C3 Tested through a real format | Collecting in core tested through the string test format and explicit enumerations; real enumerator ends in XML tests; gzip in JSON Lines tests (R80) | Pass |
| C4 Test-first | Shells per story, review gate before code (tasks) | Pass |
| C5 Design ownership | R68-R83 are proposals until confirmed (T001) | Pass |
| C6 Working example first | US6 StanForD example before any performance work; none planned | Pass |
| C7 Flat telemetries | Unchanged | Pass |
| C8 Streaming writes (5.0.0) | Each telemetry written forward to its collection; state in `TelemetryEnumeration`; never sends; memory test (R80) | Pass |
| D0 Documentation | README how-to, JSON Lines Compression, CHANGELOGs, XML docs (R79) | Pass |
| S0 Developer-chosen types | Unchanged; collecting creates no telemetry | Pass |
| S1 Fail fast | Refusals before writing (R78); group names validated (R72) | Pass |
| A1 No third-party packages | BCL only | Pass |
| A5 No output names in core | Formats name extensions and content types | Pass |

Re-checked after Phase 1 design: no change.

## Project Structure

### Documentation (this feature)

```text
specs/006-collections/
├── plan.md
├── research.md            # R68-R83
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
│   │   ├── FormatTelemetryEnumerator.cs      # completes at the end, abandons on early Dispose
│   │   └── FormatTelemetryAsyncEnumerator.cs # same, asynchronously
│   ├── Collecting/                           # new
│   │   ├── TelemetryEnumeration.cs, TelemetryEnumerationState.cs, EnumerationPropertyKey.cs
│   │   ├── CollectingOptions.cs
│   │   ├── TelemetryCollectionGrouping.cs, TelemetryCollectionGroup.cs, TelemetryCollectionGroupHole.cs
│   │   ├── TelemetryCollectionGroupKey.OfType.cs, TelemetryCollectionGroupKeyWriter.cs (writer and handler)
│   │   ├── TelemetryCollection.cs, TelemetryCollectionState.cs, TelemetryCollectionFormat.cs
│   │   ├── TelemetryCollectionSet.cs                    # the document's set
│   │   ├── TelemetryCollectionFactory.cs, MemoryTelemetryCollectionFactory.cs, FileTelemetryCollectionFactory.cs
│   │   └── TelemetryCollectionHandler.cs
│   ├── Serialization/
│   │   ├── SerializeOptions.cs               # + Collecting and the format's hooks
│   │   └── TelemetrySerialization.Write.Collection.cs # the four overloads without an output
│   └── Writing/TelemetryCollectionStream.cs # + PendingBytes
├── test/
│   ├── CollectingLifetimeTests.cs            # US1, US5
│   ├── CollectionGroupingTests.cs            # US1 groupings and groups
│   ├── CollectingRefusalTests.cs             # US1 refusals
│   ├── CollectingAbandonTests.cs             # US2, US5 (explicit enumerations)
│   ├── CollectionHandlerTests.cs             # US3
│   ├── FileCollectionFactoryTests.cs         # US4
│   ├── CollectingMemoryTests.cs              # SC-004
│   └── Fixtures/RecordingCollectionHandler.cs, CollectingFixtures.cs
├── README.md, CHANGELOG.md
sdk/serialization/Forestry.Serialization.Xml/test/EnumerationEndTests.cs      # US1, US2, real enumerators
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

No constitution violations to justify. Notable additions: named, typed values on
`TelemetryEnumeration` used only by collecting today (R68), kept because the developer's model is a
`PipelineMessage` and later document-level features (identity, diagnostics) need a place; and three
separate settings (grouping, factory, handler) where one class could do all, because they vary
independently (R71).
