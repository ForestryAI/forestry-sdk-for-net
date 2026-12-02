# Implementation Plan: Observing a deserialization

**Branch**: `serialization-006-collections` | **Date**: 2026-12-02 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/006-collections/spec.md` (GitHub issue #141), redone 2026-12-02;
constitution 4.0.1.

## Summary

The enumeration of every deserialization becomes observable. The deserialize options gain two subscription
points, `Subscriptions` (synchronous: the BCL's `IObserver<Telemetry>`/`IObservable<Telemetry>`) and
`AsyncSubscriptions` (the package's `IAsyncObserver<T>`/`IAsyncObservable<T>`, in the shape of Orleans'
streams), each a list of subscription factories. When a deserialization's enumeration starts, an observed
enumerator wraps the format's: it calls each factory with itself as the observable, then tells every observer
each telemetry before handing it out, and completion when the source has been read, or an error otherwise
(a stop exception deriving from `OperationCanceledException` when disposed early). Telemetries, serializing and
the collection writers do not change. A client (the ADX client next) builds collections and partitions in its
observer; a StanForD example shows how. Decisions: [research.md](research.md) R68-R75.

## Technical Context

**Language/Version**: C# on .NET 10 (`RequiredTargetFrameworks`, A0)

**Primary Dependencies**: Base class library only (A1); `IObserver<T>`/`IObservable<T>` are the BCL's.

**Storage**: N/A

**Testing**: xUnit, test shells before code per story (C4), Arrange/Act/Assert comments and local documents
(A4).
- Core: subscription collections, the stop exception, the contracts' shape (no document, C3).
- XML: every notification scenario through the real enumerators, with recording observers.
- StanForD: the example observer over the masked samples.
- Performance: the XML performance tests without subscriptions, before and after (SC-003).

**Target Platform**: Any .NET 10 runtime (library)

**Project Type**: Library: the core package, tested through the XML format package; Forestry.StanForD (tests
only) for the example

**Performance Goals**: Without subscriptions, no wrapper and no allocation added. With subscriptions, one
wrapper per deserialization and no allocation per telemetry beyond the observers' own.

**Constraints**:
- C0: formats unchanged; the wrapper sits in the core's entry points.
- C1/C2: reading unchanged, one pass; observers see telemetries as they are handed out.
- Every package builds and its tests pass at every commit; `TreatWarningsAsErrors`; XML docs (D0).
- Never a real StanForD document or identifier in the repository (masked samples only).

**Scale/Scope**: Five stories, 11 functional requirements. About 6 new source files in Forestry.Serialization
(`Observing/`), changes to `DeserializeOptions` and `TelemetrySerialization.Read.cs`; tests in three projects;
four READMEs and a CHANGELOG.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Rule | Check | Status |
|---|---|---|
| C0 Format-agnostic | The observed enumerators wrap whatever the format supplies; no format reference | Pass |
| C1 Partial deserialization | Observers are told telemetries as they are handed out; nothing held | Pass |
| C2 Single pass | Unchanged | Pass |
| C3 Tested through a real format | Notifications tested through the XML package; core tests only what needs no document | Pass |
| C4 Test-first | Shells per story, review gate before code (tasks) | Pass |
| C5 Design ownership | R68-R75 proposals until confirmed (T001) | Pass |
| C6 Working example first | US5's StanForD example; no performance work beyond the no-regression check | Pass |
| C7 Flat telemetries | Unchanged | Pass |
| C8 Streaming writes | Unchanged: collecting stays the caller's (the observer's) | Pass |
| D0 Documentation | README how-to, CHANGELOG, XML docs, chunk → collection (R74) | Pass |
| S0 Developer-chosen types | Unchanged | Pass |
| S1 Fail fast | Async subscriptions refused on the sync path before reading; late subscriptions refused | Pass |
| A1 No third-party packages | BCL only; Orleans is a model, not a reference | Pass |
| A5 No output names in core | Nothing named after a document or output | Pass |

Re-checked after Phase 1 design: no change.

## Project Structure

### Documentation (this feature)

```text
specs/006-collections/
├── plan.md
├── research.md            # R68-R75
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
│   ├── Observing/                                   # new, namespace Forestry.Serialization.Observing
│   │   ├── IAsyncObserver.OfType.cs, IAsyncObservable.OfType.cs
│   │   ├── SubscriptionCollection.OfType.cs
│   │   ├── EnumerationStoppedException.cs
│   │   ├── ObservedTelemetryEnumerator.cs           # internal
│   │   └── ObservedTelemetryAsyncEnumerator.cs      # internal
│   ├── Serialization/DeserializeOptions.cs          # + Subscriptions, AsyncSubscriptions
│   └── Serialization/TelemetrySerialization.Read.cs # wraps when there are subscriptions
├── test/
│   └── ObservingContractTests.cs                    # collections, stop exception
├── README.md, CHANGELOG.md
sdk/serialization/Forestry.Serialization.Xml/test/
├── ObservingTests.US1.cs … ObservingTests.US4.cs
└── Fixtures/RecordingObserver.cs, RecordingAsyncObserver.cs
sdk/stanford/Forestry.StanForD/test/
├── ObservingSamplesTests.cs                         # US5
└── Fixtures/CollectingObserver.cs                   # the example: a client's collections
README.md (root), sdk/parquet/Forestry.Parquet/README.md,
sdk/stanford/Forestry.StanForD.Harvesting/README.md  # chunk → collection, a client's
```

**Structure Decision**: An `Observing` folder and namespace beside `Reading` and `Writing`; the observed
enumerators are internal decorators in the core; nothing in the formats.

## Complexity Tracking

No constitution violations to justify.
