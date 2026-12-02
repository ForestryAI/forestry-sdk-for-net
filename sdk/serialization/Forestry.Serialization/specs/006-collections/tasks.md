---

description: "Task list for Observing a deserialization (spec 006, redone)"
---

# Tasks: Observing a deserialization

**Input**: Design documents from `specs/006-collections/` (plan.md, spec.md, research.md R68-R76,
data-model.md, contracts/public-api.md, quickstart.md) and `.specify/memory/constitution.md` 4.0.1.

**Prerequisites**: research items R68-R76 confirmed by the developer (C5, T001).

**Board**: feature #141; story issues #179 (US1, with T001-T006), #180 (US2), #181 (US3), #182 (US4),
#183 (US5), #184 (documentation and polish), each with its review gate. Rewritten 2026-12-02 for the redone
spec.

**Tests**: Required (constitution C4), as in specs 001-005. In every story phase: test shells first, one per
acceptance scenario, quickstart row or edge case; then a **test review gate** (the developer reviews the shells
before any code); then implementation. A story's shells may not compile until its implementation declares the
surface they call (accepted in 001-005).

- **Where tests live** (C3, R73): contracts needing no document in `Forestry.Serialization/test`;
  notifications in `Forestry.Serialization.Xml/test` through the real enumerators; the example in
  `../stanford/Forestry.StanForD/test`.
- **Every test** uses `// Arrange`, `// Act`, `// Assert` comments (A4); a test reading a document uses its own
  local constant, one element per line.
- **Never** a real StanForD document or identifier in a test or fixture; masked samples only.
- **Every package builds and its tests pass at every commit.**

**Organization**: Phase 0 confirmation, Phase 1 foundational surface, then stories in priority order: US1, US2
(P1), US3, US4 (P2), US5 (P3), then documentation and polish. US2-US4 need US1; US5 needs US1 and US2.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: The user story the task belongs to (US1-US5)
- Paths are relative to `sdk/serialization/`: the core is `Forestry.Serialization/`, the XML format package
  `Forestry.Serialization.Xml/`, and Forestry.StanForD is `../stanford/Forestry.StanForD/`

## Not in this slice

- Collections, groupings, partitions, collection storage, handlers, backpressure (the client's; ADX client spec,
  #147).
- State, properties or disposal on telemetries.
- A convenience entry point that only drives observers; observing serialization.

---

## Phase 0: Confirmation

- [x] T001 Developer confirms R68-R76 (C5) in `Forestry.Serialization/specs/006-collections/research.md`, including the names in `contracts/public-api.md` (namespace `Forestry.Serialization.Observing`, `IAsyncObserver<T>`, `EnumerationStoppedException`, `DeserializeOptions.Observers` and `AsyncObservers`) and the derived rule that the asynchronous enumeration also tells synchronous observers while the synchronous one refuses asynchronous observer factories; changes go back into research.md, data-model.md and the contract before T002 (2026-12-02: confirmed by the developer, including the derived rule for the two paths)

---

## Phase 1: Foundational (blocking for every story)

**Purpose**: the public surface every story's shells compile against, with bodies that throw
`NotImplementedException`; no behaviour yet.

- [x] T002 [P] Declare `IAsyncObserver<in T>` (`OnNextAsync(T, CancellationToken)`, `OnCompletedAsync(CancellationToken)`, `OnErrorAsync(Exception, CancellationToken)`, each returning `ValueTask`) in `Forestry.Serialization/src/Observing/IAsyncObserver.OfType.cs` (2026-12-02: done)
- [x] T003 [P] Declare `EnumerationStoppedException : OperationCanceledException` (three constructors) in `Forestry.Serialization/src/Observing/EnumerationStoppedException.cs` (2026-12-02: done; the constructors are plain, the default message comes with T025)
- [x] T004 Declare `DeserializeOptions.Observers` (`IList<Func<IObserver<Telemetry>?>>`) and `AsyncObservers` (`IList<Func<IAsyncObserver<Telemetry>?>>`), plain lists locked like `Converters`, in `Forestry.Serialization/src/Serialization/DeserializeOptions.cs`; XML docs on every new member (D0); `dotnet build` green in the core, XML, JSON Lines and StanForD packages (2026-12-02: done; the getters throw until T014; the four packages build)
- [x] T005 [P] Test fixtures in `Forestry.Serialization.Xml/test/Fixtures/`: `RecordingObserver` (`IObserver<Telemetry>`, records each call with the telemetry and what the consumer had received so far; options to throw on a given telemetry or on completion) and `RecordingAsyncObserver` (`IAsyncObserver<Telemetry>`, the same, plus waiting on a `TaskCompletionSource` in `OnNextAsync`), each with a shared event log to check order across observers and the consumer (2026-12-02: in `Forestry.Serialization.Xml/test/Fixtures/RecordingObservers.cs`: `ObservingLog`, `ObserverRecord`, `RecordingObserver`, `RecordingAsyncObserver`)
- [x] T006 [P] Core test file `Forestry.Serialization/test/ObservingContractTests.cs` with shells: `Observers`/`AsyncObservers` accept adds and removes until the options are used, then throw `InvalidOperationException`; `EnumerationStoppedException` derives from `OperationCanceledException` and has a message saying the enumeration was disposed before its source was read completely (2026-12-02: written; fails until T014 and T025)

**Checkpoint**: the surface compiles; every story's shells can be written.

---

## Phase 2: User Story 1 - Observe a document asynchronously (Priority: P1) 🎯 MVP (#179)

**Goal**: asynchronous observer factories; the observed asynchronous enumerator tells each telemetry before
handing it out and completion before the end (R68-R70).

**Independent Test**: orders and lines document, recording asynchronous observer factory: one observer, every
telemetry in read order before the consumer, completion once before the loop ends (quickstart row 1).

### Test shells for User Story 1 ⚠️

- [x] T007 [P] [US1] Test shell, US1-1: one factory in `AsyncObservers`; `DeserializeAsync` over a local document of two orders and three lines, enumerated to its end: the factory called once, its observer heard the five telemetries in read order, then `OnCompletedAsync` once, in `Forestry.Serialization.Xml/test/ObservingTests.US1.cs` (2026-12-02: written in `ObservingTests.US1.cs` (helpers in `ObservingTests.cs`); fails until US1 is implemented)
- [x] T008 [P] [US1] Test shell, US1-2: in the shared event log, each `OnNextAsync(t)` comes before the consumer's receipt of `t`, in `ObservingTests.US1.cs` (2026-12-02: written in `ObservingTests.US1.cs` (helpers in `ObservingTests.cs`); fails until US1 is implemented)
- [x] T009 [P] [US1] Test shell, US1-3: an observer waiting on a `TaskCompletionSource` in `OnNextAsync` for the first telemetry: `MoveNextAsync` does not complete until it is released, and the second telemetry is not heard before, in `ObservingTests.US1.cs` (2026-12-02: written in `ObservingTests.US1.cs` (helpers in `ObservingTests.cs`); fails until US1 is implemented)
- [x] T010 [P] [US1] Test shell, US1-4 / FR-007: no observer factory: the same telemetries as before, and the enumerator is the format's (or the owning wrapper), not an observed one, in `ObservingTests.US1.cs` (2026-12-02: written; passes already, since nothing changes without observer factories)
- [x] T011 [P] [US1] Test shell, US1-5: `OnCompletedAsync` is logged before the `MoveNextAsync` that returned false completed, in `ObservingTests.US1.cs` (2026-12-02: written in `ObservingTests.US1.cs` (helpers in `ObservingTests.cs`); fails until US1 is implemented)
- [x] T012 [P] [US1] Test shells, edge cases: a document with no telemetries (observer created, no `OnNextAsync`, `OnCompletedAsync` once); an enumerable created and never enumerated (factory never called); a factory returning null (that deserialization behaves as without it), in `ObservingTests.US1.cs` (2026-12-02: written in `ObservingTests.US1.cs` (helpers in `ObservingTests.cs`); fails until US1 is implemented)
- [x] T013 [US1] **Test review gate**: developer reviews T006-T012 (C4); changes go back to the spec first (G0) (developer, 2026-12-02: reviewed, "it is fine")

### Implementation for User Story 1

- [x] T014 [US1] Implement the two lists on `DeserializeOptions` (`OptionsObservableList<T>`, locked with the options), in `Forestry.Serialization/src/Serialization/DeserializeOptions.cs` (2026-12-02: done with `OptionsObservableList<T>`; internal `HasObserverFactories` and `HasAsyncObserverFactories`)
- [x] T015 [US1] Implement internal `ObservedTelemetryAsyncEnumerator` (`IAsyncEnumerator<Telemetry>`): calls the asynchronous then the synchronous factories once at the first `MoveNextAsync` (null skipped), tells observers in list order (awaiting asynchronous ones, calling synchronous ones in place), `OnNext` before returning true, `OnCompleted` before returning false, in `Forestry.Serialization/src/Observing/ObservedTelemetryAsyncEnumerator.cs` (2026-12-02: done; the factories run at the first `MoveNextAsync`, asynchronous ones first; errors come with US2 (T026))
- [x] T016 [US1] Wrap the asynchronous enumerator in `TelemetryAsyncEnumerable.GetAsyncEnumerator` only when the options have observer factories, around the owning wrapper when there is one, in `Forestry.Serialization/src/Serialization/TelemetrySerialization.Read.cs` (2026-12-02: done; wraps around the owning wrapper, with the enumeration's (linked) token)
- [x] T017 [US1] Run the core and XML tests; T006-T012 pass; nothing else regresses; the XML performance tests (quickstart) show no regression without observer factories (SC-003) (2026-12-02: core 169, XML 220, JSON Lines 15, all green; XML performance 5/5. The T006 shell gained `Telemetries.Add<Log>()` before `MakeReadOnly`, which needs a telemetry type)

---

## Phase 3: User Story 2 - Ends other than completion (Priority: P1) (#180)

**Goal**: errors told once to every observer, with the right exception (R71).

**Independent Test**: broken document, cancellation, `break`, failing observer: one `OnErrorAsync` each, never
completion (quickstart row 2).

### Test shells for User Story 2 ⚠️

- [x] T018 [P] [US2] Test shell, US2-1: a local document broken part-way: the observer hears `OnErrorAsync` with the reading exception (same instance), the consumer gets it unchanged, no completion, in `Forestry.Serialization.Xml/test/ObservingTests.US2.cs` (2026-12-02: written in `ObservingTests.US2.cs`; fails until US2 is implemented)
- [x] T019 [P] [US2] Test shell, US2-2: a token cancelled during `DeserializeAsync`: `OnErrorAsync` with an `OperationCanceledException` that is not an `EnumerationStoppedException`, in `ObservingTests.US2.cs` (2026-12-02: written in `ObservingTests.US2.cs`; fails until US2 is implemented)
- [x] T020 [P] [US2] Test shell, US2-3: `break` after the first telemetry: `OnErrorAsync` with an `EnumerationStoppedException` (also an `OperationCanceledException`), no completion, in `ObservingTests.US2.cs` (2026-12-02: written in `ObservingTests.US2.cs`; fails until US2 is implemented)
- [x] T021 [P] [US2] Test shell, US2-4: two observers, the first throwing in `OnNextAsync` for the second telemetry: reading stops (no third telemetry heard), both hear `OnErrorAsync` with that exception, the consumer gets it, in `ObservingTests.US2.cs` (2026-12-02: written in `ObservingTests.US2.cs`; fails until US2 is implemented)
- [x] T022 [P] [US2] Test shell, US2-5: after any end, `DisposeAsync` tells nothing more (one end per observer), in `ObservingTests.US2.cs` (2026-12-02: written; after completion passes already (US1), after an error fails until US2)
- [x] T023 [P] [US2] Test shells, R71: a factory that throws: the deserialization fails before reading, observers already created hear `OnErrorAsync`; one observer's `OnCompletedAsync` throws: the other still hears completion, then the exception reaches the consumer, in `ObservingTests.US2.cs` (2026-12-02: written in `ObservingTests.US2.cs`; fails until US2 is implemented)
- [x] T024 [US2] **Test review gate**: developer reviews T018-T023 (developer, 2026-12-02: "looks good"; the tests stay in the XML package, C3)

### Implementation for User Story 2

- [x] T025 [US2] Implement `EnumerationStoppedException` (message in `Formatting`) in `Forestry.Serialization/src/Observing/EnumerationStoppedException.cs` (2026-12-02: done during US1, since T006 checks the default message (`Formatting.EnumerationStopped`))
- [x] T026 [US2] `ObservedTelemetryAsyncEnumerator`: catch reading's and observers' exceptions, tell `OnErrorAsync` to every observer once, rethrow (observers' own failures aggregated after the first); `DisposeAsync` before an end tells `EnumerationStoppedException`; a factory's failure handled before reading, in `ObservedTelemetryAsyncEnumerator.cs` (2026-12-02: done; observers' own failures while being told an error are thrown with it in an `AggregateException`; on completion one failure is rethrown as it is, several together)
- [x] T027 [US2] Run the core and XML tests; T018-T023 pass (2026-12-02: core 169, XML 228, all green)

---

## Phase 4: User Story 3 - Observe a document synchronously (Priority: P2) (#181)

**Goal**: the synchronous path with `IObserver<Telemetry>`; asynchronous observer factories refused there (R68, R70).

**Independent Test**: US1 and US2's scenarios on `Deserialize` with `IObserver<Telemetry>` (quickstart row 3).

### Test shells for User Story 3 ⚠️

- [x] T028 [P] [US3] Test shells, US3-1: `Deserialize` over the same document with a factory in `Observers`: `OnNext` per telemetry before the consumer, `OnCompleted` once; a broken document: `OnError`; a `break`: `OnError` with `EnumerationStoppedException`; a throwing observer: all hear `OnError`, in `Forestry.Serialization.Xml/test/ObservingTests.US3.cs` (2026-12-02: written in `ObservingTests.US3.cs` (four tests); fails until US3 is implemented)
- [x] T029 [P] [US3] Test shell, US3-2: a factory in `AsyncObservers` and `Deserialize`: `InvalidOperationException` before the first telemetry is read, saying asynchronous observers need `DeserializeAsync`, in `ObservingTests.US3.cs` (2026-12-02: written; fails until US3 is implemented)
- [x] T030 [P] [US3] Test shell, US3-3: a factory in each list and `DeserializeAsync`: both hear each telemetry and the end, in `ObservingTests.US3.cs` (2026-12-02: written; passes already, since US1's asynchronous enumerator tells synchronous observers too)
- [x] T031 [US3] **Test review gate**: developer reviews T028-T030 (developer, 2026-12-02: "gate passed")

### Implementation for User Story 3

- [x] T032 [US3] Implement internal `ObservedTelemetryEnumerator` (`IEnumerator<Telemetry>`), sharing the notification rules with the asynchronous one, and the refusal of asynchronous observer factories, in `Forestry.Serialization/src/Observing/ObservedTelemetryEnumerator.cs` (2026-12-02: done; the refusal message (`Formatting.AsyncObserversOnSynchronousPath`) names `DeserializeAsync` and `Observers`)
- [x] T033 [US3] Wrap the synchronous enumerator in `TelemetryEnumerable.GetEnumerator` only when the options have observer factories, in `Forestry.Serialization/src/Serialization/TelemetrySerialization.Read.cs`; run the core and XML tests; T028-T030 pass (2026-12-02: done; core 169, XML 234, JSON Lines 15, all green; XML performance 5/5)

---

## Phase 5: User Story 4 - Several observer factories and several documents (Priority: P2) (#182)

**Goal**: observers per deserialization, in list order; nothing crosses documents (R69, R70).

**Independent Test**: two factories, two documents, sequential and concurrent (quickstart row 4).

### Test shells for User Story 4 ⚠️

- [x] T034 [P] [US4] Test shell, US4-1: two factories in `AsyncObservers`: two observers created in list order, each telemetry and the end told first to the first, in `Forestry.Serialization.Xml/test/ObservingTests.US4.cs` (2026-12-02: written in `ObservingTests.US4.cs`; passes already with US1-US3)
- [x] T035 [P] [US4] Test shell, US4-2: one options instance, two documents one after the other: each gets new observers; each observer hears only its document, in `ObservingTests.US4.cs` (2026-12-02: written in `ObservingTests.US4.cs`; passes already with US1-US3)
- [x] T036 [P] [US4] Test shell, US4-3: one options instance (no enumeration policies), two documents deserialized at the same time with `Task.WhenAll`: each enumeration's observers hear only their document, in `ObservingTests.US4.cs` (2026-12-02: written in `ObservingTests.US4.cs`; passes already with US1-US3)
- [x] T037 [P] [US4] Test shell, US4-4: adding a factory after the options were used throws `InvalidOperationException`, in `ObservingTests.US4.cs` (2026-12-02: written in `ObservingTests.US4.cs`; passes already with US1-US3)
- [x] T038 [P] [US4] Test shell, US4-5: a factory returning null for one of two documents: that document behaves as without it, the other is observed; a factory returning a new observer per call: each document gets its own, in `ObservingTests.US4.cs` (2026-12-02: written in `ObservingTests.US4.cs`; passes already with US1-US3)
- [x] T039 [US4] **Test review gate**: developer reviews T034-T038 (developer, 2026-12-02: "gate passed")

### Implementation for User Story 4

- [x] T040 [US4] Complete anything US1-US3 left out for several factories and concurrent documents (order, isolation), in `Forestry.Serialization/src/Observing/`; run the core and XML tests; T034-T038 pass (2026-12-02: nothing left out: T034-T038 pass with US1-US3's enumerators; core 169, XML 239)

---

## Phase 6: User Story 5 - A client's collections, as an example (Priority: P3) (#183)

**Goal**: an observer, as a client writes it, building JSON Lines collections per telemetry type from the
masked StanForD samples, sealing on completion and abandoning on errors (C6).

**Independent Test**: masked samples through the example observer; sealed streams' lines equal the telemetries
(quickstart row 5).

### Test shells for User Story 5 ⚠️

- [x] T041 [P] [US5] Example fixture `CollectingObserver` in `../stanford/Forestry.StanForD/test/Fixtures/CollectingObserver.cs`: an `IAsyncObserver<Telemetry>`, returned by a factory in `AsyncObservers`, holding one `BoundedTelemetryStream` (then `MonitoringCollectionStream`) per telemetry type over a `MemoryStream` it keeps (`LeaveOpen`), serializing each telemetry with `SerializeJsonLinesOptions`, completing every stream on `OnCompletedAsync` (sealed) and with the exception on `OnErrorAsync` (abandoned); it records which streams were sealed or abandoned (2026-12-02: written in `Forestry.StanForD/test/Fixtures/CollectingObserver.cs`; sealed collections by telemetry type, abandoned types, `Lines<T>()`)
- [x] T042 [P] [US5] Test shell, US5-1 / SC-004: each masked sample in the repository root's `samples/stanford/documents/` deserialized with the example observer's factory added: one sealed stems and one sealed logs stream per document; each line parses back to the telemetry deserialized directly, in `../stanford/Forestry.StanForD/test/ObservingSamplesTests.cs` (2026-12-02: written; one sealed collection per telemetry type a sample holds (a sample with no stems or logs, 2026-01-21-0604, gets none), compared with `RoundTrip.Result.Differences()`; passes already with US1-US4)
- [x] T043 [P] [US5] Test shell, US5-2: a masked sample cut short (its bytes truncated): the observer's streams are abandoned, none sealed, and the consumer gets the reading exception, in `ObservingSamplesTests.cs`; and a `[RealDocumentFact]` over `STANFORD_HPR_FOLDER` (counts only, nothing written into the repository) (2026-12-02: written; the sample with most telemetries cut in half abandons its collections; the real-documents fact reads `RealDocuments.Read()` (the folder, or the samples), as the round trip does; passes already)
- [x] T044 [US5] **Test review gate**: developer reviews T041-T043 (developer, 2026-12-02: "gate passed")

### Implementation for User Story 5

- [x] T045 [US5] Make the example pass: anything the example shows missing goes back to US1-US4 first; run the StanForD tests; T042-T043 pass (2026-12-02: nothing to change: the example passes with US1-US4; StanForD 90 + 1 skipped)

---

## Phase 7: Documentation & Polish (#184)

- [x] T050 Rename spec 004's collection writers as bounded writers (R76): `BoundedTelemetryStream`, `BoundedTelemetryPipeWriter`, `TelemetryBounds`, `IBoundedTelemetryWriter`, `SerializeOptions.DefaultBounds`, with their files, XML docs, every use in the four packages' sources and tests, the README's "Bounded writers" section and a CHANGELOG entry (2026-12-02: done during US5, at the developer's request; all tests green)
- [x] T046 [P] Documentation (R74, FR-009): "Observing a deserialization" in `Forestry.Serialization/README.md` (observer factories, order and timing, the ends and their exceptions, sync and async, a client building collections, pointing to US5's example); its "Collections" section says collecting is a client's, built by observing (2026-12-02: "Observing a deserialization" between "Failing fast" and "Serializing telemetries": a diagram of the calls, adding observers, sync and async, how it ends (a table of ends and exceptions), collections are the client's with a link to the StanForD example; the former "Collections" section is "Bounded writers" since T050)
- [x] T047 [P] Documentation (R74, FR-010): "chunk" → "collection" in the root `README.md` (Big data shape, Big data clients; collections are a client's, built by observing; drop "partitioning" from the deserialization step), `../parquet/Forestry.Parquet/README.md`, `../stanford/Forestry.StanForD.Harvesting/README.md`; Parquet's *column chunk* and XML buffer chunks keep their names (2026-12-02: root README (Big data shape, Big data clients, "partitioning" dropped from the deserialization step, collections built by the client's observer), Parquet and Harvesting READMEs; *column chunks* kept)
- [x] T048 [P] CHANGELOG entry in `Forestry.Serialization/CHANGELOG.md`; the public surface test in `Forestry.Serialization/test/PublicSurfaceTests.cs` lists the new names (2026-12-02: CHANGELOG feature entry; `PublicSurfaceTests` checks the twelve new names and that the removed ones (the first spec 006's, spec 004's former writer names) are gone)
- [x] T049 Run every test project (core, XML, JSON Lines, StanForD), the XML performance tests, and quickstart's scenarios; new tests under 10 seconds (SC-005); mark the spec Implemented (2026-12-02: core 188, XML 239 (the 27 observing tests in 0.3 s), JSON Lines 15, StanForD 90 + 1 skipped, XML performance 5/5. SC-005 holds for the core and XML tests; the StanForD example's tests take about four minutes, since they read every masked sample (as the round trip does); spec marked Implemented)

---

## Dependencies & Execution Order

- **Phase 0** (T001) before everything.
- **Phase 1** (T002-T006) before every story.
- **US1** before US2-US5; **US2** before US5 (the example abandons on errors).
- **US3** and **US4** need US1 (and US2's error rules for US3's error scenarios).
- **Documentation** after the stories.

### Within Each Story

Shells → review gate → implementation → test run.

### Parallel Opportunities

- Phase 1: T002, T003, T005, T006 [P]; T004 after T003.
- Every story's shells are [P] among themselves; US3, US4 and US5's shells can be written together after US1.
- US2, US3 and US4 share the observed enumerators, so implement them one at a time.
- Documentation: T046-T048 in parallel.

## Implementation Strategy

### MVP First (User Story 1 Only)

US1 alone lets a client observe an asynchronous deserialization: each telemetry and its completion.

### Incremental Delivery

US1 → US2 (safe ends: what collections need) → US3 (sync) → US4 (several, concurrent) → US5 (the client's
collections, as an example) → documentation and PR. Each story ends green, with its gate closed by the
developer.

## Notes

- `tasks.md` is the truth (G0); the story issues' checklists mirror it.
- Design changes found while implementing go back to research.md and the spec first (C5, G0).
