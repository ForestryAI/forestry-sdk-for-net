# Research: Observing a deserialization

Decisions for spec 006 (#141), redone 2026-12-02. Numbered after spec 005's R58-R67; the first spec 006's
R68-R83 (collections in the package) were removed with it and stay in git history (commit `6b7c7ba` and
later). Each item is a proposal until the developer confirms it (C5).

## The layer underneath

Today an entry point returns an enumerable; its enumerator, the format's, is created when enumeration starts
(`TelemetrySerialization.Read.cs`), and an async one may be wrapped to release what the entry point owns
(`OwningTelemetryAsyncEnumerator`). Observing wraps it once more:

```
DeserializeAsync(document, options)            ── enumerable, enumerated once
  GetAsyncEnumerator()
    format's enumerator  ──wrapped by──►  observed enumerator (+ observers created here, once, by the factories)
                                            │
MoveNextAsync ─► format reads stem 1 ─► await each observer.OnNextAsync(stem 1) ─► return true (consumer gets stem 1)
MoveNextAsync ─► format reads log 1  ─► await each observer.OnNextAsync(log 1)  ─► return true
   …
MoveNextAsync ─► format: no more     ─► await each observer.OnCompletedAsync()  ─► return false
DisposeAsync  ─► (already ended: nothing more to tell)

ends otherwise:  reading throws          ─► OnErrorAsync(that exception)       ─► rethrow
                 token cancelled         ─► OnErrorAsync(OperationCanceledException) ─► rethrow
                 an observer throws      ─► OnErrorAsync(its exception) to all ─► rethrow
                 DisposeAsync before end ─► OnErrorAsync(EnumerationStoppedException)
```

**Worked example**: a client's observer writing JSON Lines per telemetry type, document of 2 stems and 3 logs
(stem 1, log 1, log 2, stem 2, log 3):

| Call | Observer does | Consumer |
|---|---|---|
| `OnNextAsync(stem 1)` | opens `stems` stream, serializes stem 1 | gets stem 1 |
| `OnNextAsync(log 1)`, `(log 2)` | opens `logs` stream, serializes both | gets them |
| `OnNextAsync(stem 2)`, `(log 3)` | serializes into the open streams | gets them |
| `OnCompletedAsync()` | completes both collection streams (seal), hands them on | loop ends |

Had reading failed at log 2: `OnErrorAsync(ex)` instead, and the observer completes its streams with the
exception (abandoned) and deletes them; the consumer gets the exception.

## R68 - Observer contracts

- **Decision**:
  - Synchronous: the BCL's `IObserver<Telemetry>` (developer, 2026-12-02: "they have Microsoft for sync and
    ours for async").
  - Asynchronous, in `Forestry.Serialization.Observing`, in the shape of Microsoft Orleans' streams:
    ```csharp
    public interface IAsyncObserver<in T>
    {
        ValueTask OnNextAsync(T value, CancellationToken cancellationToken);
        ValueTask OnCompletedAsync(CancellationToken cancellationToken);
        ValueTask OnErrorAsync(Exception error, CancellationToken cancellationToken);
    }
    ```
    Orleans' `IAsyncObserver<T>` (as recalled: `Task OnNextAsync(T item, StreamSequenceToken? token = null)`,
    `Task OnCompletedAsync()`, `Task OnErrorAsync(Exception ex)`) is the model; ours uses `ValueTask` (no
    allocation when an observer completes synchronously, as most writes do), takes a `CancellationToken` (the
    enumeration's), and drops Orleans' stream sequence token. No reference to Orleans or System.Reactive (A1).
  - No public observable: a deserialization's observers come from the options' factories (R69), so an
    `IAsyncObservable<T>` would have no public use yet; it can come with a per-call subscription later
    (developer, 2026-12-02: "enough with the observer").
- **Rationale**: FR-001; the BCL has no awaitable observer; the name mirrors `IObserver<T>`, reading as "the
  same, awaitable".
- **Alternatives considered**: One abstract observer class with both paths (the developer chose two shapes);
  `IObserver<T>` with async work queued by the observer (no backpressure, errors lost); a public
  `IAsyncObservable<T>` that factories subscribe to (dropped as unneeded).

## R69 - Observer factories on the deserialize options

- **Decision**: Two plain lists on `DeserializeOptions`, locked with the options like `Converters`
  (`OptionsObservableList<T>`, no new public type):
  - `Observers`: `IList<Func<IObserver<Telemetry>?>>`;
  - `AsyncObservers`: `IList<Func<IAsyncObserver<Telemetry>?>>`.

  When a deserialization's enumeration starts, every factory is called once, in list order; each returned
  observer hears that deserialization; null skips it. Usually a factory returns a new observer per document:
  ```csharp
  options.AsyncObservers.Add(() => new CollectingObserver(writeOptions));
  options.Observers.Add(() => new CountingObserver());
  ```
  Observers are of `Telemetry`; there is no registration per telemetry type (developer, 2026-12-02): an
  observer filters with `is`; a typed adapter can come later without changing the contract
  (`IAsyncObserver<in T>` is contravariant, so an observer of `Telemetry` already serves any type, not the
  reverse).
- **Rationale**: FR-002: options are shared and locked, an observer holds per-document state, so the options
  hold factories, not observers (developer: "a factory per deserialization"); "collection" is kept out of
  the package's vocabulary (developer).
- **Alternatives considered**: A `SubscriptionCollection<T>` type (a new type, and "collection" means
  something else here); factories called with the deserialization's observable (more flexible, more to
  learn); instances in the options (state crosses documents); typed registration (rules for exact or derived
  types, ordering, ends without matching telemetries).

## R70 - The observed enumerators

- **Decision**: Internal `ObservedTelemetryEnumerator` and `ObservedTelemetryAsyncEnumerator` wrap the format's
  enumerator (or `OwningTelemetryAsyncEnumerator`) in `TelemetrySerialization.Read.cs`, only when the options
  have observer factories (FR-007: no wrapper, no cost, otherwise). They call the factories once, at the first
  move, and tell the returned observers in list order (asynchronous factories' observers first, then
  synchronous ones, on the asynchronous path).
  - `MoveNext(Async)`: read; a telemetry → tell `OnNext(Async)`, then return true; the end → tell
    `OnCompleted(Async)`, then return false.
  - `Dispose(Async)` before an end → tell `OnError(Async)` with `EnumerationStoppedException`; after an end →
    nothing more.
  - The asynchronous enumerator awaits asynchronous observers and calls synchronous ones in place; the
    synchronous enumerator refuses to start while `AsyncObservers` is not empty (FR-006).
- **Rationale**: A decorator keeps the formats' enumerators unchanged (C0: formats supply only reading) and
  is the one place every entry point passes through.

## R71 - Errors

- **Decision**:
  - Reading throws: every observer hears `OnError(that exception)`; then it is rethrown as it is.
  - Cancellation: the token's `OperationCanceledException`, the same way.
  - An observer's `OnNext` throws: reading stops; every observer, the failing one included, hears
    `OnError(that exception)`; then it is rethrown (developer, Q2).
  - A factory throws: observers already created hear `OnError`; the exception is rethrown before reading.
  - `OnError` or `OnCompleted` of one observer throws: the others are still told; afterwards the first
    exception of the enumeration (reading's, or the observer's) is rethrown, the observers' own failures in an
    `AggregateException` after it when there is more than one.
  - Disposed before the end: `EnumerationStoppedException : OperationCanceledException`, message "The
    enumeration was disposed before its source was read completely", so code treating cancellation treats it
    alike, and its type tells a `break` apart (developer, Q1).
- **Rationale**: FR-005; every observer can always abandon what it built.

## R72 - Telemetries and serialization unchanged

- **Decision**: No properties, no `Dispose`, no enumeration reference on `Telemetry`; serializing, format
  writers and what the collection writers do unchanged (renamed bounded writers, R76); constitution 4.0.1
  unchanged (observing is reading; C8's "collecting is the caller's" holds).
- **Rationale**: FR-008; the developer's recap (2026-12-02).

## R73 - Tests

- **Decision**:
  - Core (`Forestry.Serialization.Tests`): `Observers`/`AsyncObservers` locking, `EnumerationStoppedException`
    (derives from `OperationCanceledException`, message) (C3: no document needed).
  - XML (`Forestry.Serialization.Xml.Tests`): every notification scenario of US1-US4 through the real
    enumerators, with recording observers (sync and async) in the XML test fixtures.
  - StanForD (`Forestry.StanForD.Tests`): US5's example observer over the masked samples, writing JSON Lines
    into `BoundedTelemetryStream`s per telemetry type; real documents with `[RealDocumentFact]`.
  - Performance: the XML performance tests (`Performance.runsettings`) run before and after, without
    observer factories (SC-003).
- **Rationale**: C3, C4, C6.

## R74 - Documentation

- **Decision**: Forestry.Serialization's README gains "Observing a deserialization" (observer factories, order
  and timing, the ends and their exceptions, sync and async, a client building collections, pointing to the
  example); its "Collections" section says collecting is a client's, built by observing. "Chunk" →
  "collection" in the root README, Forestry.Parquet's and Forestry.StanForD.Harvesting's READMEs, saying
  collections are a client's; "partitioning" removed from the root README's deserialization step. CHANGELOG.
- **Rationale**: FR-009, FR-010, D0.

## R76 - Bounded writers

- **Decision**: Spec 004's collection writers are renamed after what they do, bounding and counting an output,
  since collections are a client's: `MonitoringCollectionStream` → `BoundedTelemetryStream`,
  `MonitoringCollectionPipeWriter` → `BoundedTelemetryPipeWriter`, `MonitoringCollectionOptions` →
  `TelemetryBounds`, `ICollectionWriter` → `IBoundedTelemetryWriter` (internal `ICollectionWriterSequence` →
  `IBoundedTelemetryWriterSequence`), `SerializeOptions.DefaultCollectionOptions` → `DefaultBounds`. Members and
  behaviour unchanged; their XML docs speak of a bounded output; the README's "Collections" section becomes
  "Bounded writers". Spec 004's documents keep the old names as history.
- **Rationale**: "Monitoring" and "Collection" belonged to the first spec 006's idea of collections in the
  package (developer, during US5). "Bounded" reads with `IsFull` and names the limits.
- **Alternatives considered**: "Buffering" (they pass bytes through; the reading side already uses buffering,
  `PipeReaderBuffering`); "Counting" (names half of what they do).

## R75 - Order of work

- **Decision**: Contracts and options (foundational) → US1 (async observing) → US2 (ends) → US3 (sync) → US4
  (several observer factories and documents) → US5 (example) → documentation.
- **Rationale**: Each story is testable on its own; the async path first, as the client's.
