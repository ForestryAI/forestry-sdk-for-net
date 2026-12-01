---

description: "Task list for Collections (spec 006)"
---

# Tasks: Collections

**Input**: Design documents from `specs/006-collections/` (plan.md, spec.md, research.md R68-R81,
data-model.md, contracts/public-api.md, quickstart.md) and `.specify/memory/constitution.md` 5.0.0.

**Prerequisites**: research items R68-R81 confirmed by the developer (C5, T001).

**Board**: feature #141; story issues to be created from this list after T001, each with its review
gate.

**Tests**: Required (constitution C4), as in specs 001-005. In every story phase: test shells first,
one per acceptance scenario, quickstart row or edge case; then a **test review gate** (the developer
reviews the shells before any code); then implementation. A story's shells may not compile until its
implementation declares the surface they call (accepted in 001-005).

- **Where tests live** (C3, R79): collecting in `Forestry.Serialization/test` through the string test
  format (`TestingSerializeOptions`) and `TelemetryEnumeration.Begin()`; real enumerator ends in
  `Forestry.Serialization.Xml/test`; gzip in `Forestry.Serialization.JsonLines/test`; the StanForD
  example in `../stanford/Forestry.StanForD/test`.
- **Every test** uses `// Arrange`, `// Act`, `// Assert` comments (A4); a test reading a document uses
  its own local constant, one element per line. File store tests use a temporary folder per test,
  deleted at the end.
- **Never** a real StanForD document or identifier in a test or fixture; masked samples only.
- **Every package builds and its tests pass at every commit.**

**Organization**: Phase 0 confirmation, Phase 1 foundational surface, then stories in priority order:
US1, US2 (P1), US3, US4 (P2), US5, US6 (P3), then polish. US2-US5 need US1; US6 needs US1-US4.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: The user story the task belongs to (US1-US6)
- Paths are relative to `sdk/serialization/`: the core is `Forestry.Serialization/`, the XML format
  package `Forestry.Serialization.Xml/`, the JSON Lines package `Forestry.Serialization.JsonLines/`,
  and Forestry.StanForD is `../stanford/Forestry.StanForD/`

## Not in this slice

- Sending collections (ADX client spec), `BinaryContent`, System.ClientModel.
- Partition metadata (#147); only the partition function is called.
- Collections spanning documents, a maximum age, compaction, a setting to hand full collections on
  before completion; document identity and replay; Parquet collecting (only `PendingBytes`).

---

## Phase 0: Confirmation

- [ ] T001 Developer confirms R68-R81 (C5) in `Forestry.Serialization/specs/006-collections/research.md`, including the names in `contracts/public-api.md` (namespace `Forestry.Serialization.Collecting`, `TelemetryEnumeration`, `CollectingOptions`, `CollectionStore`, `CollectionHandler`, `SealedCollection`); changes go back into research.md, data-model.md and the contract before T002

---

## Phase 1: Foundational (blocking for every story)

**Purpose**: the public surface every story's shells compile against, with bodies that throw
`NotImplementedException`; no behaviour yet.

- [ ] T002 [P] Declare `TelemetryEnumerationState` (`Running`, `Completed`, `Abandoned`) and `TelemetryEnumeration` (`Begin`, `State`, `SetProperty(Type, object?)`, `TryGetProperty(Type, out object?)`, `Attach`, `Complete`, `CompleteAsync`, `Dispose`, `DisposeAsync`) in `Forestry.Serialization/src/Collecting/TelemetryEnumerationState.cs` and `TelemetryEnumeration.cs`, and `Telemetry.Enumeration` (public getter, internal setter) in `Forestry.Serialization/src/Telemetry.cs`
- [ ] T003 [P] Declare `CollectionKey` (record struct: `TelemetryType` "the telemetry's type name when types are separated; null when mixed", `PartitionKey` "null, or a path-safe text (`/` separates folders; empty, `..` and invalid path characters refused)", `Unique` "Version 7 GUID") and `CollectionFormat` (record: `MediaType`, `Extension`, `ContentEncoding`) in `Forestry.Serialization/src/Collecting/CollectionKey.cs` and `CollectionFormat.cs`
- [ ] T004 [P] Declare abstract `CollectionStore` (sync and async `OpenWrite`, `Seal`, `MarkReady`, `Keep`, `Delete`, `OpenRead`; `GetLength`; `Recover`/`RecoverAsync`), `MemoryCollectionStore` and `FileCollectionStore(string root)` in `Forestry.Serialization/src/Collecting/CollectionStore.cs`, `MemoryCollectionStore.cs`, `FileCollectionStore.cs`
- [ ] T005 [P] Declare abstract `CollectionHandler` (`Handle`, `HandleAsync`, static `Keep`) and `SealedCollection` (`Key`, `TelemetryTypes` "in order of first appearance", `PartitionKey`, `Format`, `Size`, `TelemetryCount`, `SealedAt`, `OpenRead`, `OpenReadAsync`, `Keep`, `Dispose`, `DisposeAsync`) in `Forestry.Serialization/src/Collecting/CollectionHandler.cs` and `SealedCollection.cs`
- [ ] T006 [P] Declare `CollectingOptions` (`Store` required; `Handler` default `CollectionHandler.Keep`; `PartitionKey`; `SeparateTelemetryTypes` `bool?` "null: the format decides"; `Limits`; `EndOfSourceSeals` default true) in `Forestry.Serialization/src/Collecting/CollectingOptions.cs`; `SerializeOptions.Collecting`, `protected virtual CreateCollectionStream(Stream, MonitoringCollectionOptions)`, `protected virtual CollectionFormat CollectionFormat` and `protected virtual bool HasOneSchemaPerOutput` (false) in `Forestry.Serialization/src/Serialization/SerializeOptions.cs`; `protected virtual long PendingBytes` in `Forestry.Serialization/src/Writing/MonitoringCollectionStream.cs`
- [ ] T007 Declare the four overloads without an output (`Serialize(Telemetry, SerializeOptions)`, `Serialize(IEnumerable<Telemetry>, SerializeOptions)`, `SerializeAsync(Telemetry, SerializeOptions, CancellationToken)`, `SerializeAsync(IAsyncEnumerable<Telemetry>, SerializeOptions, CancellationToken)`) in `Forestry.Serialization/src/Serialization/TelemetrySerialization.Collect.cs`; XML docs on every new member (D0); `dotnet build` green
- [ ] T008 [P] Test fixture `RecordingCollectionHandler` (records each `SealedCollection` with its bytes read at hand-over and the order; options to throw, wait on a `TaskCompletionSource`, keep or dispose) in `Forestry.Serialization/test/Fixtures/RecordingCollectionHandler.cs`, and a `CollectingFixtures` helper creating `TestingSerializeOptions` with collecting on a `MemoryCollectionStore` in `Forestry.Serialization/test/Fixtures/CollectingFixtures.cs`

**Checkpoint**: the surface compiles; every story's shells can be written.

---

## Phase 2: User Story 1 - A document's telemetries become sealed collections (Priority: P1) 🎯 MVP

**Goal**: collecting per (type, partition key) within an enumeration, sealed on limits and held,
handed on at completion; the enumerators complete the enumeration (R68, R70-R72, R75, R76).

**Independent Test**: memory store and recording handler; two telemetry types; one collection in call
order (mixed) or one per type (separated), after the enumeration ended, not before (quickstart row 1).

### Test shells for User Story 1 ⚠️

- [ ] T009 [P] [US1] Test shell, US1-1: an explicit enumeration serializing stem 1, log 1, log 2, stem 2, log 3 with types not separated, `Complete()`: the handler received one collection whose lines are in that order, `TelemetryTypes` [Stem, Log], `TelemetryCount` 5 and `Size` matching the bytes, in `Forestry.Serialization/test/CollectingLifetimeTests.cs`
- [ ] T010 [P] [US1] Test shells, US1-2 and US1-4: the same with `SeparateTelemetryTypes = true`: two collections, Stem (stem 1, stem 2) and Log (log 1, log 2, log 3) in call order; and after the last serialize, before `Complete()`, the handler has received nothing, in `CollectingLifetimeTests.cs`
- [ ] T011 [P] [US1] Test shells, US1-3 and US1-5: a test options subclass with `HasOneSchemaPerOutput = true` separates types when `SeparateTelemetryTypes` is null, and refuses `false` when the options lock; with types separated and only `Stem` telemetries, no `Log` key exists in the store, in `CollectingLifetimeTests.cs`
- [ ] T012 [P] [US1] Test shell, US1-6 and research's worked example: `MaxTelemetries = 5`, 3 stems and 9 logs: types separated gives two `Log` collections (5 and 4) and one `Stem` (3); mixed gives 5, 5 and 2 in read order; no telemetry split, all handed on only at `Complete()`, in sealing order, in `CollectingLifetimeTests.cs`
- [ ] T013 [P] [US1] Test shell, US1-7: a partition function giving two keys: one collection per key (and type, when separated), each key on its handle, in `CollectingLifetimeTests.cs`
- [ ] T014 [P] [US1] Test shell, US1-8: one options instance, two enumerations one after the other: each enumeration's collections are its own and handed on at its own completion, in `CollectingLifetimeTests.cs`
- [ ] T015 [P] [US1] Test shells, refusals (R77): collecting overloads with options without `Collecting`; a telemetry with no enumeration; a telemetry of an ended enumeration; `EndOfSourceSeals = false` when the options lock; a partition key that is empty or contains `..`; each `InvalidOperationException` or `ArgumentException` with nothing written, in `Forestry.Serialization/test/CollectingRefusalTests.cs`
- [ ] T016 [P] [US1] Test shell, edge case: a telemetry larger than `TargetSize` gets a collection of its own, sealed after it, in `CollectingLifetimeTests.cs`
- [ ] T017 [P] [US1] Test shell, R81: `Serialize(IEnumerable<Telemetry>, Stream, …)` with `Stem` and `Log` telemetries mixed writes each by its own type definition and the string test format reads them back in order, in `Forestry.Serialization/test/SerializeTests.cs`; and FR-002: with collecting off, the existing overloads with an output write exactly as before (same bytes as a spec 004 run), in `CollectingLifetimeTests.cs`
- [ ] T018 [P] [US1] Test shells, real enumerators complete (sync `Deserialize` and async `DeserializeAsync` over a local document with stems and logs, each telemetry serialized with collecting): handed on after the loop ends normally, `Telemetry.Enumeration.State` is `Completed`, in `Forestry.Serialization.Xml/test/EnumerationEndTests.cs`
- [ ] T019 [US1] **Test review gate**: developer reviews T009-T018 (C4); changes go back to the spec first (G0)

### Implementation for User Story 1

- [ ] T020 [US1] Implement `TelemetryEnumeration` (state, property bag, internal end callbacks sync and async, `Begin`, `Attach`, `Complete`/`CompleteAsync`, ending once) in `Forestry.Serialization/src/Collecting/TelemetryEnumeration.cs`
- [ ] T021 [US1] `TelemetryBuilder` creates one `TelemetryEnumeration` per enumeration and sets it on every telemetry it constructs (copies keep it) in `Forestry.Serialization/src/Reading/TelemetryBuilder.cs`; `FormatTelemetryEnumerator` calls `Complete()` and `FormatTelemetryAsyncEnumerator` `CompleteAsync()` where `MoveNext` reaches the end, before returning false, in `Forestry.Serialization/src/Reading/`
- [ ] T022 [US1] Implement `MemoryCollectionStore` (write, seal, ready, keep, delete, read again with its length; keys by state for tests) in `Forestry.Serialization/src/Collecting/MemoryCollectionStore.cs`
- [ ] T023 [US1] Implement `CollectionKey` validation and creation (R76), `CollectingOptions` locking with the options and its refusals, `SerializeOptions.CreateCollectionStream` default and `CollectionFormat` default (`application/octet-stream`, no extension, no encoding), `PendingBytes` counted by `IsFull`, `HasOneSchemaPerOutput` false by default with its refusal of `SeparateTelemetryTypes = false`, in the files of T003, T006
- [ ] T024 [US1] Implement internal `Collection` (store key, `MonitoringCollectionStream`, count, seal, sealed time) and `Collector` (open by group: partition key, plus type when separated by the settings or `HasOneSchemaPerOutput`; seal on `IsFull` and hold, at completion seal the rest, mark all ready, hand each on in sealing order through `CollectionHandler.Handle`/`HandleAsync` with a `SealedCollection`) in `Forestry.Serialization/src/Collecting/Collection.cs` and `Collector.cs`; `CollectionHandler.Keep` and `SealedCollection` read/keep in their files
- [ ] T025 [US1] Implement the four overloads (refusals R77, collector found or created in the enumeration's bag under the options, one telemetry per call through the existing writing path with a pooled buffer) in `Forestry.Serialization/src/Serialization/TelemetrySerialization.Collect.cs`
- [ ] T026 [US1] Run the core and XML tests; T009-T018 pass; nothing else regresses

**Checkpoint**: collections work end to end with the memory store and the default or a recording
handler.

---

## Phase 3: User Story 2 - An enumeration that does not finish abandons its collections (Priority: P1)

**Goal**: any end other than completion deletes every collection of the enumeration, open or held
(R68, R72).

**Independent Test**: exception, `break`, cancellation after some telemetries: the handler received
nothing and the store is empty (quickstart row 2).

### Test shells for User Story 2 ⚠️

- [ ] T027 [P] [US2] Test shell, US2-1: a local XML document broken part-way (sync and async): the exception reaches the test unchanged, the handler received nothing, the memory store holds nothing, in `Forestry.Serialization.Xml/test/EnumerationEndTests.cs`
- [ ] T028 [P] [US2] Test shell, US2-2: `break` after some telemetries: abandoned, store empty, state `Abandoned`, in `EnumerationEndTests.cs`
- [ ] T029 [P] [US2] Test shell, US2-3: a cancellation token cancelled during `DeserializeAsync`: abandoned, in `EnumerationEndTests.cs`
- [ ] T030 [P] [US2] Test shell, US2-4: a `Log` collection full and held, then the document fails: it is deleted with the open ones, handler received nothing, in `EnumerationEndTests.cs`
- [ ] T031 [P] [US2] Test shell, US2-5 and edge case: serializing throws inside the loop (a partition function that throws): the exception reaches the test from that serialize call, the enumeration is abandoned when disposed, in `EnumerationEndTests.cs`
- [ ] T032 [P] [US2] Test shell: an explicit enumeration disposed without `Complete()` abandons; `Complete()` after `Dispose()` does nothing, in `Forestry.Serialization/test/CollectingAbandonTests.cs`
- [ ] T033 [US2] **Test review gate**: developer reviews T027-T032

### Implementation for User Story 2

- [ ] T034 [US2] Enumerators call `Abandon` from `Dispose`/`DisposeAsync` when not completed, in `Forestry.Serialization/src/Reading/FormatTelemetryEnumerator.cs` and `FormatTelemetryAsyncEnumerator.cs`; `TelemetryEnumeration.Dispose`/`DisposeAsync` abandon unless completed
- [ ] T035 [US2] `Collector` on abandon: complete each open collection stream with an exception, delete every open and held collection from the store, never call the handler, in `Forestry.Serialization/src/Collecting/Collector.cs`
- [ ] T036 [US2] Run the core and XML tests; T027-T032 pass

---

## Phase 4: User Story 3 - The handler owns sealed collections (Priority: P2)

**Goal**: ownership of stored bytes, keep or delete, exceptions, backpressure (R74).

**Independent Test**: handlers that read twice then delete, keep, throw, wait; check the store
(quickstart row 3).

### Test shells for User Story 3 ⚠️

- [ ] T037 [P] [US3] Test shell, US3-1: default handler: the collections stay in the store (kept), in `Forestry.Serialization/test/CollectionHandlerTests.cs`
- [ ] T038 [P] [US3] Test shell, US3-2: a handler reads a collection twice: same bytes, `GetLength` equal to `Size` before reading, in `CollectionHandlerTests.cs`
- [ ] T039 [P] [US3] Test shell, US3-3: a handler that disposes the handle: the store no longer holds it; reading it afterwards throws, in `CollectionHandlerTests.cs`
- [ ] T040 [P] [US3] Test shell, US3-4: a handler that throws for the first of three collections: the other two are still handed on, the first is kept, the exception is thrown from `Complete()`; two throwing: `AggregateException`, in `CollectionHandlerTests.cs`
- [ ] T041 [P] [US3] Test shell, US3-5: a handler waiting on a `TaskCompletionSource`: `CompleteAsync()` does not finish until it is released, in `CollectionHandlerTests.cs`
- [ ] T042 [P] [US3] Test shell, US3-6: the handle names the telemetry types it holds, partition key, format, telemetry count, size, sealed time (UTC, within the test's run) and key, in `Forestry.Serialization/test/CollectionHandlerTests.cs`
- [ ] T043 [P] [US3] Test shell: the synchronous path (`Complete()`) calls `Handle`, the asynchronous one (`CompleteAsync()`) `HandleAsync`, never the other, in `CollectionHandlerTests.cs`
- [ ] T044 [US3] **Test review gate**: developer reviews T037-T043

### Implementation for User Story 3

- [ ] T045 [US3] `SealedCollection.Dispose`/`DisposeAsync` delete unless kept; `Keep` marks kept in the store; reading after deletion throws, in `Forestry.Serialization/src/Collecting/SealedCollection.cs`
- [ ] T046 [US3] `Collector` hands on one at a time, awaiting each, keeps a collection whose handler threw, continues, then rethrows (one: as is; several: `AggregateException`), in `Forestry.Serialization/src/Collecting/Collector.cs`
- [ ] T047 [US3] Run the core tests; T037-T043 pass

---

## Phase 5: User Story 4 - Collections on disk survive a crash (Priority: P2)

**Goal**: `FileCollectionStore` with state folders and `Recover` (R73).

**Independent Test**: collections in a temp folder; a new store's `Recover` hands on `ready/`,
deletes `open/` and `sealed/`, leaves `kept/` (quickstart row 4).

### Test shells for User Story 4 ⚠️

- [ ] T048 [P] [US4] Test shell, US4-1: collecting with the file store: kept collections are files under `kept/{partition}/{unique}` when mixed and `kept/{type}/{partition}/{type}-{unique}` when separated, readable after the store is gone, in `Forestry.Serialization/test/FileCollectionStoreTests.cs`
- [ ] T049 [P] [US4] Test shell, US4-2: a file in `ready/`: a new store's `Recover(handler)` hands it on; `RecoverAsync` the same, in `FileCollectionStoreTests.cs`
- [ ] T050 [P] [US4] Test shell, US4-3: files in `open/` and `sealed/`: deleted by `Recover`, never handed on, in `FileCollectionStoreTests.cs`
- [ ] T051 [P] [US4] Test shell, US4-4: a file in `kept/`: left alone by `Recover`, in `FileCollectionStoreTests.cs`
- [ ] T052 [P] [US4] Test shell: an abandoned enumeration leaves no file in any state folder, in `FileCollectionStoreTests.cs`
- [ ] T053 [US4] **Test review gate**: developer reviews T048-T052

### Implementation for User Story 4

- [ ] T054 [US4] Implement `FileCollectionStore` (folders `open/`, `sealed/`, `ready/`, `kept/`; state changes by `File.Move` within the root; sync and async members; `GetLength` from the file; a type folder only when separated, partition key segments as folders) in `Forestry.Serialization/src/Collecting/FileCollectionStore.cs`
- [ ] T055 [US4] Implement `CollectionStore.Recover`/`RecoverAsync` (store-specific listing of ready keys, deletion of the rest, each ready key handed to the handler as a `SealedCollection` rebuilt from the file) in `Forestry.Serialization/src/Collecting/CollectionStore.cs` and `FileCollectionStore.cs`
- [ ] T056 [US4] Run the core tests; T048-T052 pass

---

## Phase 6: User Story 5 - Telemetries without an enumeration (Priority: P3)

**Goal**: `TelemetryEnumeration.Begin()` and `Attach` for hand-built telemetries (R69).

**Independent Test**: hand-built telemetries sealed on `Complete`, abandoned on `Dispose` or with an
exception (quickstart row 5).

### Test shells for User Story 5 ⚠️

- [ ] T057 [P] [US5] Test shell, US5-1: `Begin()`, `Attach` each hand-built telemetry, serialize, `Complete()`: handed on, in `Forestry.Serialization/test/CollectingLifetimeTests.cs`
- [ ] T058 [P] [US5] Test shell, US5-2: the same ended by `Dispose()` without completion: abandoned; `Attach` of a telemetry that already has an enumeration throws, in `Forestry.Serialization/test/CollectingAbandonTests.cs`
- [ ] T059 [US5] **Test review gate**: developer reviews T057-T058

### Implementation for User Story 5

- [ ] T060 [US5] Complete anything US1/US2 left out for explicit enumerations (`Attach` refusal), in `Forestry.Serialization/src/Collecting/TelemetryEnumeration.cs`; run the core tests

---

## Phase 7: User Story 6 - StanForD documents into JSON Lines collections (Priority: P3)

**Goal**: JSON Lines compression and format; the masked StanForD samples collected on the file store
(R75, R79; C6).

**Independent Test**: masked samples into collections; one Stem and one Log collection per document;
lines equal telemetries; gzip equal to plain (quickstart row 6).

### Test shells for User Story 6 ⚠️

- [ ] T061 [P] [US6] Test shells: `Compression = None` gives format `application/jsonl`, `.jsonl`, no encoding; `Gzip` gives `.jsonl.gz`, `gzip`, a complete gzip stream whose lines equal the plain run; `SizeIsCompressed` with gzip refused; a mixed collection (Stem and Log lines) reads back line by line, each by its own type (R81), in `Forestry.Serialization.JsonLines/test/JsonLinesCollectingTests.cs`
- [ ] T062 [P] [US6] Test shell, US6-1 / SC-002: each masked sample in the repository root's `samples/stanford/documents/` deserialized and collected as JSON Lines on a file store in a temp folder: mixed, one collection per document in read order; separated, one Stem and one Log collection per document; line counts equal to the telemetry counts, each line parsing back to the telemetry deserialized directly, in `../stanford/Forestry.StanForD/test/CollectingSamplesTests.cs`
- [ ] T063 [P] [US6] Test shell, US6-2: the same with gzip, lines equal, in `CollectingSamplesTests.cs`; and a `[RealDocumentFact]` over `STANFORD_HPR_FOLDER` (counts only, nothing written into the repository)
- [ ] T064 [US6] **Test review gate**: developer reviews T061-T063

### Implementation for User Story 6

- [ ] T065 [US6] Add `JsonLinesCompression` and `SerializeJsonLinesOptions.Compression`; override `CreateCollectionStream` (a `GZipStream` under the collection stream when `Gzip`) and `CollectionFormat`, in `Forestry.Serialization.JsonLines/src/JsonLinesCompression.cs` and `SerializeJsonLinesOptions.cs`
- [ ] T066 [US6] Run the JSON Lines and StanForD tests; T061-T063 pass

---

## Phase 8: Polish & Cross-Cutting Concerns

- [ ] T067 [P] Memory test (SC-004, C8): collecting 100,000 generated telemetries in one explicit enumeration on the memory store with small limits and a deleting handler; managed memory after a forced collection does not grow with the count, in `Forestry.Serialization/test/CollectingMemoryTests.cs`
- [ ] T068 [P] Documentation (R78, FR-020): "chunk" → "collection" in the root `README.md` (Big data shape, Big data clients; drop "partitioning" from the deserialization step), `../parquet/Forestry.Parquet/README.md`, `../stanford/Forestry.StanForD.Harvesting/README.md`; Parquet's *column chunk* and XML buffer chunks keep their names
- [ ] T069 [P] Documentation (R78, FR-021): rewrite the "Collections" section of `Forestry.Serialization/README.md` as the how-to (switching on, the enumeration's lifetime, handler ownership, stores, recovery, what the package does not do), collection writers as a subsection; Compression section in `Forestry.Serialization.JsonLines/README.md`
- [ ] T070 [P] CHANGELOG entries in `Forestry.Serialization/CHANGELOG.md` and `Forestry.Serialization.JsonLines/CHANGELOG.md`; public surface test updated in `Forestry.Serialization/test/PublicSurfaceTests.cs`
- [ ] T071 Run every test project (core, XML, JSON Lines, StanForD) and quickstart's scenarios; core collection tests under 10 seconds (SC-006); mark the spec Implemented

---

## Dependencies & Execution Order

- **Phase 0** (T001) before everything: names may change.
- **Phase 1** (T002-T008) before every story: the surface the shells compile against.
- **US1** (Phase 2) before US2-US6.
- **US2, US3, US4, US5** each need only US1 and can proceed in any order; US2 before US4 is easier
  (abandon in memory before on disk).
- **US6** needs US1-US4 (file store and handler).
- **Polish** after all stories.

### Within Each Story

Shells → review gate → implementation → test run.

### Parallel Opportunities

- Phase 1: T002-T006 and T008 are [P] (different files); T007 after T002-T006.
- Every story's shells are [P] among themselves.
- After US1: US2 (enumerators, collector), US3 (handle, collector) and US4 (file store) touch some
  shared files (`Collector.cs`), so implement them one at a time; their shells can be written together.
- Polish: T067-T070 in parallel.

## Parallel Example: User Story 1 shells

```text
T009-T017 in Forestry.Serialization/test/CollectingLifetimeTests.cs and CollectingRefusalTests.cs
T018      in Forestry.Serialization.Xml/test/EnumerationEndTests.cs
```

## Implementation Strategy

### MVP First (User Story 1 Only)

US1 alone gives sealed collections per document on the memory store with the default handler.

### Incremental Delivery

US1 → US2 (safe ends) → US3 (handler ownership: what the ADX client builds on) → US4 (file store and
recovery) → US5 → US6 (the StanForD example) → polish and PR. Each story ends green, with its gate
closed by the developer.

## Notes

- `tasks.md` is the truth (G0); the story issues' checklists mirror it.
- Design changes found while implementing go back to research.md and the spec first (C5, G0).
