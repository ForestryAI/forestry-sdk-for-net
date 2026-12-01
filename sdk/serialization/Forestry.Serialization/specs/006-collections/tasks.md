---

description: "Task list for Collections (spec 006)"
---

# Tasks: Collections

**Input**: Design documents from `specs/006-collections/` (plan.md, spec.md, research.md R68-R83,
data-model.md, contracts/public-api.md, quickstart.md) and `.specify/memory/constitution.md` 5.0.0.

**Prerequisites**: research items R68-R83 confirmed by the developer (C5, T001).

**Board**: feature #141; story issues #179 (US1, with T001-T009), #180 (US2), #181 (US3), #182 (US4),
#183 (US5), #184 (US6, with the polish phase), each with its review gate.

**Tests**: Required (constitution C4), as in specs 001-005. In every story phase: test shells first,
one per acceptance scenario, quickstart row or edge case; then a **test review gate** (the developer
reviews the shells before any code); then implementation. A story's shells may not compile until its
implementation declares the surface they call (accepted in 001-005).

- **Where tests live** (C3, R80): collecting in `Forestry.Serialization/test` through the string test
  format (`TestingSerializeOptions`) and `TelemetryEnumeration.Begin()`; real enumerator ends in
  `Forestry.Serialization.Xml/test`; gzip in `Forestry.Serialization.JsonLines/test`; the StanForD
  example in `../stanford/Forestry.StanForD/test`.
- **Every test** uses `// Arrange`, `// Act`, `// Assert` comments (A4); a test reading a document uses
  its own local constant, one element per line. File factory tests use a temporary folder per test,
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
- Partitions and groupings by members beyond a test's (#147).
- Collections spanning documents, a maximum age, compaction, a setting to hand full collections on
  before completion; document identity and replay; Parquet collecting (only the group hook and
  `PendingBytes`).

---

## Phase 0: Confirmation

- [x] T001 Developer confirms R68-R83 (C5) in `Forestry.Serialization/specs/006-collections/research.md`, including the names in `contracts/public-api.md` (namespace `Forestry.Serialization.Collecting`, `TelemetryEnumeration`, `EnumerationPropertyKey<T>`, `CollectingOptions`, `TelemetryCollectionGrouping` with `Any` and `FromType`, `TelemetryCollectionGroup`, `TelemetryCollectionGroupKey`, `TelemetryCollection`, `TelemetryCollectionSet` or `CollectionSet`, `TelemetryCollectionFactory`, `TelemetryCollectionHandler`); changes go back into research.md, data-model.md and the contract before T003 (2026-12-01: confirmed with no changes)

---

## Phase 1: Foundational (blocking for every story)

**Purpose**: the public surface every story's shells compile against, with bodies that throw
`NotImplementedException`; no behaviour yet.

- [x] T002 Rename spec 004's writers (R83): `MonitoringCollectionStream` → `TelemetryCollectionStream`, `MonitoringCollectionPipeWriter` → `TelemetryCollectionPipeWriter`, `MonitoringCollectionOptions` → `TelemetryCollectionLimits`, `SerializeOptions.DefaultCollectionOptions` → `DefaultCollectionLimits`, with their files in `Forestry.Serialization/src/Writing/` and `Forestry.Serialization/src/Serialization/SerializeOptions.cs`, every use in the four packages' sources and tests, `Forestry.Serialization/README.md` and a CHANGELOG entry; all tests green, no behaviour change (2026-12-01: done; core 166, XML 212, JSON Lines 15, StanForD 87 + 1 skipped)
- [x] T003 [P] Declare `TelemetryEnumerationState`, `EnumerationPropertyKey<T>` and `TelemetryEnumeration` (`Begin`, `Id`, `State`, `Set`, `TryGetValue`, `Attach`, `Complete`, `CompleteAsync`, `Dispose`, `DisposeAsync`) in `Forestry.Serialization/src/Collecting/`, and `Telemetry.Enumeration` (public getter, internal setter) in `Forestry.Serialization/src/Telemetry.cs` (2026-12-01: in `Forestry.Serialization/src/Collecting/`, namespace `Forestry.Serialization`)
- [x] T004 [P] Declare `TelemetryCollectionGrouping` (`GroupOf`, `Any`, `FromType`), `TelemetryCollectionGroup` (`Name` "path-safe: letters, digits, `-`, `_`, `.`, `=`, and `/` between non-empty segments; no `..`; not empty", `TelemetryTypes` "empty: any", `Holes`, `Accepts<T>()`/`Accepts(Type)` "exact type", value equality) and `TelemetryCollectionGroupHole` (`Format`, `Text`, `ValueType`); `TelemetryCollectionGroupKey<TTelemetry>` with its formatter delegate, `TelemetryCollectionGroupKeyWriter` and the interpolated string handler `TelemetryCollectionGroupKeyHandler` in `Forestry.Serialization/src/Collecting/` (2026-12-01: done; the key record became `TelemetryCollectionGroupKey<TTelemetry>` with an interpolated string and `Holes` at the developer's review, the writer a class since a `ref struct` broke ref safety)
- [x] T005 [P] Declare abstract `TelemetryCollection` (public members and protected abstract `...Core` members per the contract), `TelemetryCollectionState`, `TelemetryCollectionFormat` and `TelemetryCollectionSet` (`EnumerationId`, `Groups`, `InGroup`, `Count`, `TelemetryCount`, `Size`, `KeepAll`/`DeleteAll` and async) in `Forestry.Serialization/src/Collecting/` (2026-12-01: done; `TelemetryCollectionFormat` names its first member `ContentType` (was `MediaType` in the contract), since the public surface test refuses names containing "Media" and it pairs with `ContentEncoding` as HTTP headers do)
- [x] T006 [P] Declare abstract `TelemetryCollectionFactory` (`Create`/`CreateAsync`, `MarkReady`/async, `Recover`/`RecoverAsync`), `MemoryTelemetryCollectionFactory`, `FileTelemetryCollectionFactory(string root)` and abstract `TelemetryCollectionHandler` (`Handle`, `HandleAsync`, static `Keep`) in `Forestry.Serialization/src/Collecting/` (2026-12-01: done; `MemoryTelemetryCollectionFactory.BufferCount` (buffers not deleted, for tests) and `FileTelemetryCollectionFactory.Root` added to the contract)
- [x] T007 [P] Declare `CollectingOptions` (`Factory` required; `Grouping` "null: the format's default"; `Handler` default `TelemetryCollectionHandler.Keep`; `Limits`; `EndOfSourceSeals` default true) in `Forestry.Serialization/src/Collecting/CollectingOptions.cs`; `SerializeOptions.Collecting` and the protected virtual `DefaultGrouping`, `RequiresSingleTelemetryType`, `CreateCollectionStream(Stream, TelemetryCollectionGroup, TelemetryCollectionLimits)`, `TelemetryCollectionFormat` in `Forestry.Serialization/src/Serialization/SerializeOptions.cs`; `protected virtual long PendingBytes` in `Forestry.Serialization/src/Writing/TelemetryCollectionStream.cs` (2026-12-01: done; `Handler` is nullable (null: `Keep`), as `Grouping`)
- [x] T008 Declare the four overloads without an output in `Forestry.Serialization/src/Serialization/TelemetrySerialization.Write.Collection.cs`; XML docs on every new member (D0); `dotnet build` green (2026-12-01: done; `dotnet build` green in the four packages)
- [x] T009 [P] Test fixtures: `RecordingCollectionHandler` (records each set with every collection's bytes read at hand-over, the order, and which method was called; options to throw, wait on a `TaskCompletionSource`, keep or delete) in `Forestry.Serialization/test/Fixtures/RecordingCollectionHandler.cs`; `CollectingFixtures` (a `TestingSerializeOptions` with collecting on a `MemoryTelemetryCollectionFactory`; a one-schema subclass; a derived `Stem` class for exact-type tests; a test grouping by a member's value) in `Forestry.Serialization/test/Fixtures/CollectingFixtures.cs` (2026-12-01: in `CollectingFixtures.cs`: `CollectedStem` (not sealed), `DerivedStem`, `CollectedLog`, `SpeciesGrouping`, `ThrowingGrouping`, `NamedGrouping`, `Line(telemetry)`, `FiveInCallOrder`, `TemporaryFolder`; `TestingSerializeOptions` gains `SingleTelemetryType` (feeding `RequiresSingleTelemetryType`, renamed from `HasOneSchemaPerOutput` at the developer's review) in place of a one-schema subclass (it is sealed and linked into the XML tests); the recording handler is linked into the XML tests)

**Checkpoint**: the surface compiles; every story's shells can be written.

---

## Phase 2: User Story 1 - A document's telemetries become its collections (Priority: P1) 🎯 MVP (#179)

**Goal**: groupings and groups, the memory factory, the document's set in the enumeration, collections
sealed when full and handed on as one set when the enumeration completes; the enumerators complete the
enumeration (R68, R70-R74, R76, R77, R81).

**Independent Test**: memory factory and recording handler; two telemetry types; after the enumeration
ended and not before, one set with one collection in call order (`Any`), or one per type (`FromType`)
(quickstart row 1).

### Test shells for User Story 1 ⚠️

- [x] T010 [P] [US1] Test shell, US1-1: an explicit enumeration serializing stem 1, log 1, log 2, stem 2, log 3 with the default grouping, `Complete()`: one set with one collection (group `collection`, sequence 1) whose lines are in that order; `Contains<Stem>()` and `Contains<Log>()`, `Count` 5, `CountOf<Stem>()` 2, `CountOf<Log>()` 3, `Size` equal to the bytes, in `Forestry.Serialization/test/CollectingLifetimeTests.cs` (2026-12-01: written; fails until US1 is implemented)
- [x] T011 [P] [US1] Test shell, US1-2: the same with `Grouping = TelemetryCollectionGrouping.FromType`: two collections, group `Stem` (stem 1, stem 2) and group `Log` (log 1, log 2, log 3), in call order, in `CollectingLifetimeTests.cs` (2026-12-01: written; fails until US1 is implemented)
- [x] T012 [P] [US1] Test shells, US1-3: the test grouping putting logs in groups named by an interpolated key on their species: one collection per value, each group's `Holes` recording the hole (null, value, `string`), stems in their own group; a key `$"{CutAt:yyyy-MM}/{Contract}"` returns the same cached group for two days of one month, records its holes, and two months give two groups; holes format with the invariant culture under `sv-SE`, in `Forestry.Serialization/test/CollectionGroupingTests.cs` (2026-12-01: written; fails until US1 is implemented)
- [x] T013 [P] [US1] Test shells, US1-4: options with `RequiresSingleTelemetryType` (the fixture's `SingleTelemetryType`) and no grouping groups by type; with `Any` it is refused with `InvalidOperationException` when the first collection would be created, nothing written, in `CollectionGroupingTests.cs` (2026-12-01: written; fails until US1 is implemented)
- [x] T014 [P] [US1] Test shell, US1-5: after the last serialize and before `Complete()`, the handler has received nothing, in `CollectingLifetimeTests.cs` (2026-12-01: written; fails until US1 is implemented)
- [x] T015 [P] [US1] Test shell, US1-6: `FromType` and only `Stem` telemetries: the set holds no `Log` collection and the factory no `Log` buffer, in `CollectingLifetimeTests.cs` (2026-12-01: written; fails until US1 is implemented)
- [x] T016 [P] [US1] Test shell, US1-7 and research's worked example: `MaxTelemetries = 5`, 3 stems and 9 logs: `FromType` gives Stem.1 (3), Log.1 (5), Log.2 (4); `Any` gives collection.1 (5), .2 (5), .3 (2) in read order; no telemetry split; all in the set only at `Complete()`, in `CollectingLifetimeTests.cs` (2026-12-01: written; fails until US1 is implemented)
- [x] T017 [P] [US1] Test shell, US1-8: one options instance, two enumerations one after the other: each set holds only its own collections, handed on at its own completion, in `CollectingLifetimeTests.cs` (2026-12-01: written; fails until US1 is implemented)
- [x] T018 [P] [US1] Test shells, US1-9 and groups: with the derived `Stem` class only, `Contains<Stem>()` is false and `Contains<DerivedStem>()` true; `FromType`'s group for the derived class does not accept `Stem`; groups with equal name, types and holes are equal; `Any` and `FromType` return the same group instance per type, in `CollectionGroupingTests.cs` (2026-12-01: written; fails until US1 is implemented)
- [x] T019 [P] [US1] Test shells, refusals (R78): collecting overloads with options without `Collecting`; a telemetry with no enumeration; a telemetry of an ended enumeration; a telemetry its group does not accept; `EndOfSourceSeals = false` when the options lock; a group name empty, with `..` or an invalid character, and a key writing such a text (`ArgumentException`); each with nothing written, in `Forestry.Serialization/test/CollectingRefusalTests.cs` (2026-12-01: written; fails until US1 is implemented)
- [x] T020 [P] [US1] Test shells, edge cases: a telemetry larger than `TargetSize` gets a collection of its own; an enumeration with no serialized telemetry hands no set, in `CollectingLifetimeTests.cs` (2026-12-01: written; fails until US1 is implemented)
- [x] T021 [P] [US1] Test shells, R81 and FR-002: `Serialize(IEnumerable<Telemetry>, Stream, …)` with `Stem` and `Log` mixed writes each by its own type definition and reads back in order; with collecting off, the overloads with an output write exactly as before, in `Forestry.Serialization/test/SerializeTests.cs` (2026-12-01: written; the mixed-output test passes already (R81), the collections-on test fails until US1)
- [x] T022 [P] [US1] Test shells, real enumerators complete (sync `Deserialize` and async `DeserializeAsync` over a local document with stems and logs, each telemetry serialized with collecting): the set is handed on after the loop ends normally, `Telemetry.Enumeration.State` is `Completed`, in `Forestry.Serialization.Xml/test/EnumerationEndTests.cs` (2026-12-01: written; fails until US1 is implemented)
- [ ] T023 [US1] **Test review gate**: developer reviews T010-T022 (C4); changes go back to the spec first (G0)

### Implementation for User Story 1

- [ ] T024 [US1] Implement `TelemetryEnumeration` (Id, state, typed values, internal end callbacks sync and async, `Begin`, `Attach`, `Complete`/`CompleteAsync`, ending once) and `EnumerationPropertyKey<T>` in `Forestry.Serialization/src/Collecting/`
- [ ] T025 [US1] `TelemetryBuilder` creates one `TelemetryEnumeration` per enumeration and sets it on every telemetry it constructs (copies keep it) in `Forestry.Serialization/src/Reading/TelemetryBuilder.cs`; `FormatTelemetryEnumerator` completes it and `FormatTelemetryAsyncEnumerator` completes it asynchronously where `MoveNext` reaches the end, before returning false, in `Forestry.Serialization/src/Reading/`
- [ ] T026 [US1] Implement `TelemetryCollectionGroup` (validation, value equality, exact-type `Accepts`), `TelemetryCollectionGroupHole`, `TelemetryCollectionGroupKey<TTelemetry>` (formatter, `[ThreadStatic]` writer, handler writing into a reused `char` buffer through `ISpanFormattable` with the invariant culture, groups cached by text through a span alternate lookup), `TelemetryCollectionGrouping.Any` and `FromType` (cached groups) in `Forestry.Serialization/src/Collecting/`
- [ ] T027 [US1] Implement `TelemetryCollection` (public members over the protected core; counts per exact type; seal: complete the collection stream, record `SealedAt`; state changes) and `MemoryTelemetryCollectionFactory` with its collection, in `Forestry.Serialization/src/Collecting/TelemetryCollection.cs` and `MemoryTelemetryCollectionFactory.cs`
- [ ] T028 [US1] Implement `TelemetryCollectionSet` (creation order, groups, open collection and next sequence per group internally, totals; on completion seal the open ones, `Factory.MarkReady`, hand to the handler; `KeepAll`/`DeleteAll`), and `TelemetryCollectionHandler.Keep`, in `Forestry.Serialization/src/Collecting/TelemetryCollectionSet.cs` and `TelemetryCollectionHandler.cs`
- [ ] T029 [US1] Implement `CollectingOptions` locking and refusals; `SerializeOptions` defaults (`DefaultGrouping`: `Any`, or `FromType` when `RequiresSingleTelemetryType`; refusal of a group accepting other than one type when `RequiresSingleTelemetryType`; `CreateCollectionStream` plain; `TelemetryCollectionFormat` `application/octet-stream`); `PendingBytes` counted by `IsFull`, in the files of T007
- [ ] T030 [US1] Implement the four overloads (refusals R78; the set found or created in the enumeration under the options' key; group, accept check, open or create collection, write through the existing path, seal when full) in `Forestry.Serialization/src/Serialization/TelemetrySerialization.Write.Collection.cs`
- [ ] T031 [US1] Run the core and XML tests; T010-T022 pass; nothing else regresses

**Checkpoint**: collections work end to end with the memory factory and the default or a recording
handler.

---

## Phase 3: User Story 2 - An enumeration that does not finish deletes its collections (Priority: P1) (#180)

**Goal**: any end other than completion deletes every collection of the document (R68, R73).

**Independent Test**: exception, `break`, cancellation after some telemetries: the handler received
nothing and no buffer remains (quickstart row 2).

### Test shells for User Story 2 ⚠️

- [ ] T032 [P] [US2] Test shell, US2-1: a local XML document broken part-way (sync and async): the exception reaches the test unchanged, the handler received nothing, the memory factory holds no buffer, in `Forestry.Serialization.Xml/test/EnumerationEndTests.cs`
- [ ] T033 [P] [US2] Test shell, US2-2: `break` after some telemetries: deleted, state `Abandoned`, in `EnumerationEndTests.cs`
- [ ] T034 [P] [US2] Test shell, US2-3: a cancellation token cancelled during `DeserializeAsync`: deleted, in `EnumerationEndTests.cs`
- [ ] T035 [P] [US2] Test shell, US2-4: a collection sealed because it was full, then the document fails: deleted with the others, in `EnumerationEndTests.cs`
- [ ] T036 [P] [US2] Test shell, US2-5: a grouping that throws inside the loop: the exception reaches the test from that serialize call; the collections are deleted when the enumerator is disposed, in `EnumerationEndTests.cs`
- [ ] T037 [P] [US2] Test shell: an explicit enumeration disposed without `Complete()` deletes; `Complete()` after `Dispose()` does nothing, in `Forestry.Serialization/test/CollectingAbandonTests.cs`
- [ ] T038 [US2] **Test review gate**: developer reviews T032-T037

### Implementation for User Story 2

- [ ] T039 [US2] Enumerators abandon the enumeration from `Dispose`/`DisposeAsync` when not completed, in `Forestry.Serialization/src/Reading/FormatTelemetryEnumerator.cs` and `FormatTelemetryAsyncEnumerator.cs`; `TelemetryEnumeration.Dispose`/`DisposeAsync` abandon unless completed
- [ ] T040 [US2] `TelemetryCollectionSet` on abandon: complete each open collection stream with an exception, delete every collection, never call the handler, in `Forestry.Serialization/src/Collecting/TelemetryCollectionSet.cs`
- [ ] T041 [US2] Run the core and XML tests; T032-T037 pass

---

## Phase 4: User Story 3 - The handler owns the document's collections (Priority: P2) (#181)

**Goal**: ownership of collections, keep or delete, exceptions, backpressure, the set's view (R73-R75).

**Independent Test**: handlers that read twice then delete, keep, throw, wait; check the buffers
(quickstart row 3).

### Test shells for User Story 3 ⚠️

- [ ] T042 [P] [US3] Test shell, US3-1: default handler: every collection's state is `Kept` and its buffer remains, in `Forestry.Serialization/test/CollectionHandlerTests.cs`
- [ ] T043 [P] [US3] Test shell, US3-2: a handler reads a collection twice: same bytes, `Size` known before reading and equal to the bytes read, in `CollectionHandlerTests.cs`
- [ ] T044 [P] [US3] Test shell, US3-3: a handler that calls `DeleteAll()`: no buffer remains; reading a deleted collection throws, in `CollectionHandlerTests.cs`
- [ ] T045 [P] [US3] Test shell, US3-4: a handler that deletes one collection then throws: the others are kept, the exception is thrown from `Complete()` unchanged, in `CollectionHandlerTests.cs`
- [ ] T046 [P] [US3] Test shell, US3-5: a handler waiting on a `TaskCompletionSource`: `CompleteAsync()` does not finish until it is released, in `CollectionHandlerTests.cs`
- [ ] T047 [P] [US3] Test shell, US3-6: the set's `EnumerationId`, `Groups`, `InGroup`, `Count`, `TelemetryCount`, `Size`; each collection's group, sequence, types, counts, bytes written, size, format and sealed time (UTC, within the test's run); each group's name, types and keys, in `CollectionHandlerTests.cs`
- [ ] T048 [P] [US3] Test shell: the synchronous end (`Complete()`) calls `Handle`, the asynchronous one (`CompleteAsync()`) `HandleAsync`, never the other, in `CollectionHandlerTests.cs`
- [ ] T049 [US3] **Test review gate**: developer reviews T042-T048

### Implementation for User Story 3

- [ ] T050 [US3] `Collection.Keep`/`Delete` and async through the core members, state checks (reading a deleted collection throws), in `Forestry.Serialization/src/Collecting/TelemetryCollection.cs`
- [ ] T051 [US3] `TelemetryCollectionSet` hand-over: wait for the handler; on its exception keep every collection not deleted, then rethrow, in `Forestry.Serialization/src/Collecting/TelemetryCollectionSet.cs`
- [ ] T052 [US3] Run the core tests; T042-T048 pass

---

## Phase 5: User Story 4 - Collections on disk survive a crash (Priority: P2) (#182)

**Goal**: `FileTelemetryCollectionFactory` with a folder per document, the manifest and `Recover` (R74).

**Independent Test**: collections in a temp folder; a new factory's `Recover` hands on `ready/` sets,
deletes `pending/`, leaves `kept/` (quickstart row 4).

### Test shells for User Story 4 ⚠️

- [ ] T053 [P] [US4] Test shell, US4-1: collecting with the file factory: kept collections are files under `kept/{enumeration id}/` named `{group name}.{sequence}{extension}` (a group name's `/` segments as folders), readable after the factory is gone, in `Forestry.Serialization/test/FileCollectionFactoryTests.cs`
- [ ] T054 [P] [US4] Test shell, US4-2: a completed document left in `ready/` (handler that throws before deciding, then a new factory): `Recover(handler)` hands on one set with the same groups (names, types, holes) and collections (sequence, counts, sizes, format); `RecoverAsync` the same, in `FileCollectionFactoryTests.cs`
- [ ] T055 [P] [US4] Test shell, US4-3: a document left in `pending/` (enumeration never ended): deleted by `Recover`, never handed on, in `FileCollectionFactoryTests.cs`
- [ ] T056 [P] [US4] Test shell, US4-4: collections in `kept/`: left alone by `Recover`, in `FileCollectionFactoryTests.cs`
- [ ] T057 [P] [US4] Test shell: an abandoned enumeration leaves no folder in `pending/`, `ready/` or `kept/`, in `FileCollectionFactoryTests.cs`
- [ ] T058 [US4] **Test review gate**: developer reviews T053-T057

### Implementation for User Story 4

- [ ] T059 [US4] Implement `FileTelemetryCollectionFactory` and its collection (`pending/{id}/` while running; `MarkReady` writes `collections.json` with System.Text.Json and renames the folder to `ready/{id}/`; `Keep` moves a file to `kept/{id}/`; `Delete` deletes; sync and async), in `Forestry.Serialization/src/Collecting/FileTelemetryCollectionFactory.cs`
- [ ] T060 [US4] Implement `FileTelemetryCollectionFactory.Recover`/`RecoverAsync` (delete `pending/`; rebuild each `ready/` set from its manifest and hand it to the handler; leave `kept/`), in `FileTelemetryCollectionFactory.cs`
- [ ] T061 [US4] Run the core tests; T053-T057 pass

---

## Phase 6: User Story 5 - Telemetries without an enumeration (Priority: P3) (#183)

**Goal**: `TelemetryEnumeration.Begin()` and `Attach` for hand-built telemetries (R69).

**Independent Test**: hand-built telemetries handed on at `Complete`, deleted at `Dispose`
(quickstart row 5).

### Test shells for User Story 5 ⚠️

- [ ] T062 [P] [US5] Test shell, US5-1: `Begin()`, `Attach` each hand-built telemetry, serialize, `Complete()`: the set is handed on, in `Forestry.Serialization/test/CollectingLifetimeTests.cs`
- [ ] T063 [P] [US5] Test shell, US5-2: the same ended by `Dispose()` without completion: deleted; `Attach` of a telemetry that already has an enumeration throws, in `Forestry.Serialization/test/CollectingAbandonTests.cs`
- [ ] T064 [US5] **Test review gate**: developer reviews T062-T063

### Implementation for User Story 5

- [ ] T065 [US5] Complete anything US1/US2 left out for explicit enumerations (`Attach` refusal), in `Forestry.Serialization/src/Collecting/TelemetryEnumeration.cs`; run the core tests

---

## Phase 7: User Story 6 - StanForD documents into JSON Lines collections (Priority: P3) (#184)

**Goal**: JSON Lines compression and format; the masked StanForD samples collected on the file factory
(R76, R80; C6).

**Independent Test**: masked samples into collections, `Any` and `FromType`; lines equal telemetries;
gzip equal to plain (quickstart row 6).

### Test shells for User Story 6 ⚠️

- [ ] T066 [P] [US6] Test shells: `Compression = None` gives format `application/jsonl`, `.jsonl`, no encoding; `Gzip` gives `.jsonl.gz`, `gzip`, a complete gzip stream whose lines equal the plain run; `SizeIsCompressed` with gzip refused; a mixed collection (Stem and Log lines) reads back line by line, each by its own type (R81), in `Forestry.Serialization.JsonLines/test/JsonLinesCollectingTests.cs`
- [ ] T067 [P] [US6] Test shell, US6-1 / SC-002: each masked sample in the repository root's `samples/stanford/documents/` deserialized and collected as JSON Lines on a file factory in a temp folder: with `Any`, one collection per document in read order; with `FromType`, one Stem and one Log collection per document; line counts equal to the telemetry counts, each line parsing back to the telemetry deserialized directly, in `../stanford/Forestry.StanForD/test/CollectingSamplesTests.cs`
- [ ] T068 [P] [US6] Test shell, US6-2: the same with gzip, lines equal, in `CollectingSamplesTests.cs`; and a `[RealDocumentFact]` over `STANFORD_HPR_FOLDER` (counts only, nothing written into the repository)
- [ ] T069 [US6] **Test review gate**: developer reviews T066-T068

### Implementation for User Story 6

- [ ] T070 [US6] Add `JsonLinesCompression` and `SerializeJsonLinesOptions.Compression`; override `CreateCollectionStream` (a `GZipStream` under the collection stream when `Gzip`) and `TelemetryCollectionFormat`, in `Forestry.Serialization.JsonLines/src/JsonLinesCompression.cs` and `SerializeJsonLinesOptions.cs`
- [ ] T071 [US6] Run the JSON Lines and StanForD tests; T066-T068 pass

---

## Phase 8: Polish & Cross-Cutting Concerns

- [ ] T072 [P] Memory test (SC-004, C8): collecting 100,000 generated telemetries in one explicit enumeration on the memory factory with small limits and a handler deleting each set; managed memory after a forced collection does not grow with the count, in `Forestry.Serialization/test/CollectingMemoryTests.cs`
- [ ] T073 [P] Documentation (R79, FR-024): "chunk" → "collection" in the root `README.md` (Big data shape, Big data clients; drop "partitioning" from the deserialization step; "one telemetry type per file" as the `FromType` grouping an external-table client chooses), `../parquet/Forestry.Parquet/README.md`, `../stanford/Forestry.StanForD.Harvesting/README.md`; Parquet's *column chunk* and XML buffer chunks keep their names
- [ ] T074 [P] Documentation (R79, FR-025): rewrite the "Collections" section of `Forestry.Serialization/README.md` as the how-to (switching on, groupings and groups, collections and factories, the enumeration's lifetime, the handler, recovery, what the package does not do), collection writers as a subsection; Compression section in `Forestry.Serialization.JsonLines/README.md`
- [ ] T075 [P] CHANGELOG entries in `Forestry.Serialization/CHANGELOG.md` and `Forestry.Serialization.JsonLines/CHANGELOG.md`; public surface test updated in `Forestry.Serialization/test/PublicSurfaceTests.cs`
- [ ] T076 Run every test project (core, XML, JSON Lines, StanForD) and quickstart's scenarios; core collection tests under 10 seconds (SC-006); mark the spec Implemented

---

## Dependencies & Execution Order

- **Phase 0** (T001) before everything: names may change.
- **Phase 1** (T003-T009) before every story: the surface the shells compile against.
- **US1** (Phase 2) before US2-US6.
- **US2, US3, US4, US5** each need only US1; US2 before US4 is easier (deletion in memory before on
  disk).
- **US6** needs US1-US4 (file factory and handler).
- **Polish** after all stories.

### Within Each Story

Shells → review gate → implementation → test run.

### Parallel Opportunities

- Phase 1: T002 first (renames files the others touch); then T003-T007 and T009 are [P] (different files); T008 after T003-T007.
- Every story's shells are [P] among themselves.
- After US1: US2, US3 and US4 share `TelemetryCollectionSet.cs` and `TelemetryCollection.cs`, so implement them one at a
  time; their shells can be written together.
- Polish: T072-T075 in parallel.

## Parallel Example: User Story 1 shells

```text
T010-T020 in Forestry.Serialization/test/CollectingLifetimeTests.cs, CollectionGroupingTests.cs, CollectingRefusalTests.cs
T021      in Forestry.Serialization/test/SerializeTests.cs
T022      in Forestry.Serialization.Xml/test/EnumerationEndTests.cs
```

## Implementation Strategy

### MVP First (User Story 1 Only)

US1 alone gives each document's collections, by the chosen grouping, on the memory factory with the
default handler.

### Incremental Delivery

US1 → US2 (safe ends) → US3 (handler ownership: what the ADX client builds on) → US4 (file factory
and recovery) → US5 → US6 (the StanForD example) → polish and PR. Each story ends green, with its gate
closed by the developer.

## Notes

- `tasks.md` is the truth (G0); the story issues' checklists mirror it.
- Design changes found while implementing go back to research.md and the spec first (C5, G0).
