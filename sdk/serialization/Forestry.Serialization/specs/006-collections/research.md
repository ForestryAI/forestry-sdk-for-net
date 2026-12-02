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
    format's enumerator  ──wrapped by──►  observed enumerator (+ subscriptions created here, once)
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

## R68 - Observer and observable contracts

- **Decision**:
  - Synchronous: the BCL's `IObserver<Telemetry>` and `IObservable<Telemetry>` (developer, 2026-12-02: "they
    have Microsoft for sync and ours for async").
  - Asynchronous, in `Forestry.Serialization.Observing`, in the shape of Microsoft Orleans' streams:
    ```csharp
    public interface IAsyncObserver<in T>
    {
        ValueTask OnNextAsync(T value, CancellationToken cancellationToken);
        ValueTask OnCompletedAsync(CancellationToken cancellationToken);
        ValueTask OnErrorAsync(Exception error, CancellationToken cancellationToken);
    }

    public interface IAsyncObservable<out T>
    {
        ValueTask<IAsyncDisposable> SubscribeAsync(IAsyncObserver<T> observer, CancellationToken cancellationToken);
    }
    ```
    Orleans' `IAsyncObserver<T>` (as recalled: `Task OnNextAsync(T item, StreamSequenceToken? token = null)`,
    `Task OnCompletedAsync()`, `Task OnErrorAsync(Exception ex)`) and `IAsyncObservable<T>` (`SubscribeAsync`
    returning a subscription handle) are the model; ours use `ValueTask` (no allocation when an observer
    completes synchronously, as most writes do), take a `CancellationToken` (the enumeration's), and drop
    Orleans' stream sequence token. No reference to Orleans or System.Reactive (A1).
- **Rationale**: FR-001; the BCL has no awaitable observer; the names mirror `IObserver<T>`/`IObservable<T>` so
  the pair reads as "the same, awaitable".
- **Alternatives considered**: One abstract observer class with both paths (the developer chose two shapes);
  `IObserver<T>` with async work queued by the observer (no backpressure, errors lost).

## R69 - Subscription points on the deserialize options

- **Decision**: Two lists on `DeserializeOptions`, locked with the options:
  - `Subscriptions`: `Action<IObservable<Telemetry>>` entries;
  - `AsyncSubscriptions`: `Func<IAsyncObservable<Telemetry>, CancellationToken, ValueTask>` entries.

  Each entry is a subscription factory: when a deserialization's enumeration starts, it is called with that
  deserialization's observable and subscribes the observers it wants, usually a new one per document:
  ```csharp
  options.AsyncSubscriptions.Add(async (deserialization, cancellationToken) =>
      await deserialization.SubscribeAsync(new CollectingObserver(factory), cancellationToken));
  options.Subscriptions.Add(deserialization => deserialization.Subscribe(new CountingObserver()));
  ```
  Both lists are `SubscriptionCollection<TSubscription>` (`IReadOnlyList`, `Add`, `Remove`, `Clear`), refusing
  changes once the options are read-only.
- **Rationale**: FR-002: options are shared and locked, an observer holds per-document state, so the options
  hold factories, not observers (developer: "a factory per deserialization"). Giving the factory the
  observable uses both contracts and lets one factory subscribe zero, one or several observers.
- **Alternatives considered**: A factory returning an observer (`Func<IObserver<Telemetry>?>`): simpler, but
  the observable would only exist internally; instances in the options (state crosses documents).

## R70 - The observed enumerators

- **Decision**: Internal `ObservedTelemetryEnumerator` and `ObservedTelemetryAsyncEnumerator` wrap the format's
  enumerator (or `OwningTelemetryAsyncEnumerator`) in `TelemetrySerialization.Read.cs`, only when the options
  have subscriptions (FR-007: no wrapper, no cost, otherwise). Each is the deserialization's observable: its
  `Subscribe`/`SubscribeAsync` accepts observers only while the factories run, before the first read
  (later: `InvalidOperationException`); a returned handle unsubscribes (that observer hears nothing more,
  no end). Observers are told in subscription order.
  - `MoveNext(Async)`: read; a telemetry → tell `OnNext(Async)`, then return true; the end → tell
    `OnCompleted(Async)`, then return false.
  - `Dispose(Async)` before an end → tell `OnError(Async)` with `EnumerationStoppedException`; after an end →
    nothing more.
  - The asynchronous enumerator awaits asynchronous observers and calls synchronous ones in place; the
    synchronous enumerator refuses to start while `AsyncSubscriptions` is not empty (FR-006).
- **Rationale**: A decorator keeps the formats' enumerators unchanged (C0: formats supply only reading) and
  is the one place every entry point passes through.

## R71 - Errors

- **Decision**:
  - Reading throws: every observer hears `OnError(that exception)`; then it is rethrown as it is.
  - Cancellation: the token's `OperationCanceledException`, the same way.
  - An observer's `OnNext` throws: reading stops; every observer, the failing one included, hears
    `OnError(that exception)`; then it is rethrown (developer, Q2).
  - A factory throws: observers already subscribed hear `OnError`; the exception is rethrown before reading.
  - `OnError` or `OnCompleted` of one observer throws: the others are still told; afterwards the first
    exception of the enumeration (reading's, or the observer's) is rethrown, the observers' own failures in an
    `AggregateException` after it when there is more than one.
  - Disposed before the end: `EnumerationStoppedException : OperationCanceledException`, message "The
    enumeration was disposed before its source was read completely", so code treating cancellation treats it
    alike, and its type tells a `break` apart (developer, Q1).
- **Rationale**: FR-005; every observer can always abandon what it built.

## R72 - Telemetries and serialization unchanged

- **Decision**: No properties, no `Dispose`, no enumeration reference on `Telemetry`; serializing, format
  writers and the collection writers (`MonitoringCollectionStream`, `MonitoringCollectionPipeWriter`,
  `MonitoringCollectionOptions`) unchanged; constitution 4.0.1 unchanged (observing is reading; C8's "collecting
  is the caller's" holds).
- **Rationale**: FR-008; the developer's recap (2026-12-02).

## R73 - Tests

- **Decision**:
  - Core (`Forestry.Serialization.Tests`): `SubscriptionCollection` locking, `EnumerationStoppedException`
    (derives from `OperationCanceledException`, message), `IAsyncObserver`/`IAsyncObservable` shape (C3: no
    document needed).
  - XML (`Forestry.Serialization.Xml.Tests`): every notification scenario of US1-US4 through the real
    enumerators, with recording observers (sync and async) in the XML test fixtures.
  - StanForD (`Forestry.StanForD.Tests`): US5's example observer over the masked samples, writing JSON Lines
    into `MonitoringCollectionStream`s per telemetry type; real documents with `[RealDocumentFact]`.
  - Performance: the XML performance tests (`Performance.runsettings`) run before and after, without
    subscriptions (SC-003).
- **Rationale**: C3, C4, C6.

## R74 - Documentation

- **Decision**: Forestry.Serialization's README gains "Observing a deserialization" (subscription points, order
  and timing, the ends and their exceptions, sync and async, a client building collections, pointing to the
  example); its "Collections" section says collecting is a client's, built by observing. "Chunk" →
  "collection" in the root README, Forestry.Parquet's and Forestry.StanForD.Harvesting's READMEs, saying
  collections are a client's; "partitioning" removed from the root README's deserialization step. CHANGELOG.
- **Rationale**: FR-009, FR-010, D0.

## R75 - Order of work

- **Decision**: Contracts and options (foundational) → US1 (async observing) → US2 (ends) → US3 (sync) → US4
  (several subscriptions and documents) → US5 (example) → documentation.
- **Rationale**: Each story is testable on its own; the async path first, as the client's.
