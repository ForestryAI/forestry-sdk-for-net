# Feature Specification: Observing a deserialization

**Feature Branch**: `serialization-006-collections`

**Created**: 2026-12-01 (redone 2026-12-02)

**Status**: Implemented (2026-12-02; US1 #179, US2 #180, US3 #181, US4 #182, US5 #183, documentation #184)

**Input**: User description (2026-12-02): "Redo spec 006-collections and remove all code created after the
original tasks and stories. 006-collections is about making the internal enumeration when deserializing an
observable (async and sync) and having a subscription factory on the deserialize options." Source: GitHub
issue ForestryAI/forestry-sdk-for-net#141, whose collections design (2026-12-01) is replaced: collections,
groupings and partitions belong to the client, which builds them as an observer of the deserialization.

## Driving needs

- **The client owns collections** (developer, 2026-12-02): a client (e.g. the ADX client with a JSON Lines or
  Parquet format) deserializes, decides how telemetries are grouped into collections and partitions, when
  a collection is sealed or flushed, and what happens to it. Forestry.Serialization defines no collections.
- **The end of a document is an event of the deserialization** (developer, 2026-12-02): the last telemetry is
  handed out before the reader knows the source has ended, so no telemetry can say it is the last. Only the
  enumeration knows, when it ends. So the enumeration is made observable, and observers hear each telemetry
  and how the enumeration ended.
- **No state on telemetries** (developer, 2026-12-02): telemetries carry no properties and are not
  disposable; an observer keeps whatever state it needs (an open file, its groups).
- **One observer per deserialization** (developer, 2026-12-02): observers usually hold per-document state,
  while deserialize options are shared and locked; so the options hold observer factories, and each
  deserialization (each enumeration) gets observers of its own.
- **Synchronous and asynchronous** (developer, 2026-12-01, kept): the synchronous `Deserialize` overloads
  exist, so observers have synchronous methods too; leaving them out would leave developers wondering.
- **Backpressure is the client's** (developer, 2026-12-02): the enumeration only waits for an observer before
  reading on; buffering, parallel writes and batching are the client's choice.

## What exists today

Found while specifying (code read 2026-12-02):

- **Deserialize enumerations** (specs 001-003): every `Deserialize`/`DeserializeAsync` overload reads one
  document and returns an enumerable that can be enumerated once; its enumerator (from the format, through
  `DeserializeOptions`) is created when enumeration starts (`TelemetrySerialization.Read.cs`). It has two ends:
  `MoveNext` returning false once the source is completely read, and `Dispose` (always called by `foreach`,
  also after a `break` or an exception). Policies (`DeserializeOptions.Policies`) already act as telemetries
  are built and at the end (`EnumerationPolicy.Clear`), but synchronously, per telemetry type, and without
  saying how the enumeration ended.
- **Serializing** (specs 004, 005): `TelemetrySerialization.Serialize`/`SerializeAsync` write telemetries to a
  `Stream` or `PipeWriter` the caller hands in; collection writers (`MonitoringCollectionStream`,
  `MonitoringCollectionPipeWriter`, `MonitoringCollectionOptions`) count telemetries and bytes for whoever
  collects. Both stay as they are: an observer can use them.
- **The first spec 006** (2026-12-01): collections, groupings, factories and a telemetry enumeration state in
  Forestry.Serialization, with a constitution amendment (5.0.0). Its surface and shells are removed; the
  constitution stays at 4.0.1. Its decisions that still hold (synchronous and asynchronous methods, the end
  decided by the enumeration, exact types later for a client) are carried here.

## Clarifications

### Session 2026-12-02 (conversation, after the first spec 006)

- Q: Do telemetries carry state (properties, `Dispose`) for collections? → A: No. An observer keeps its own
  state; telemetries stay plain (developer).
- Q: Who builds collections and partitions? → A: The client, as an observer of the deserialization; at most
  an interface in Forestry.Serialization expresses the idea, if any (developer).
- Q: Where do observers come from? → A: Subscription factories on the deserialize options; each
  deserialization asks every factory for a new observer, so per-document state never crosses documents
  (developer: "a factory was a great idea per deserialization").
- Q: Are the observer interfaces the BCL's `IObserver<T>`? → A: No: they cannot be awaited. The package
  defines its own synchronous and asynchronous observer and observable, in the shape of Microsoft Orleans'
  streams (`IAsyncObserver<T>`, `IAsyncObservable<T>`) or a similar implementation, without referencing them
  (A1) (developer).
- Q: Who handles backpressure? → A: The client; the enumeration only waits for each observer call before
  reading on (developer).
- Q: Do the collection writers (`MonitoringCollectionStream` and its kin) change? → A: Not in what they do:
  they stay as spec 004 made them; writers have nothing to do with how a client collects (developer). Renamed
  later as bounded writers (see below).

### Session 2026-12-02 (clarifications)

- Q: How does an observer hear that the consumer stopped early (`break`, disposed before the end)? → A:
  Through the error, like any other end without completion, with an exception that says why: a stop
  exception deriving from `OperationCanceledException` (so code treating cancellation treats both alike),
  whose type and message tell "the consumer stopped before the source's end" apart from a cancellation
  (the token's own `OperationCanceledException`) and from an exception while reading (passed as it is)
  (developer: option A, the exception telling why).
- Q: What happens when an observer throws? → A: Reading stops; every observer, the failing one included, is
  told the error with that exception, then it is rethrown to the consumer (developer: option A).
- Q: What shape is an observer? → A: Two shapes, two subscription points on the deserialize options:
  synchronous observers are the BCL's `IObserver<Telemetry>` (Microsoft's), asynchronous observers the
  package's own asynchronous observer, so a developer sees at once which is which (developer: option B).
  The synchronous enumeration tells synchronous observers only, and refuses to start while asynchronous
  observer factories exist (it cannot await them); the asynchronous enumeration tells both, synchronous observers
  called in place (derived from the developer's answer, to confirm at the plan's gate).
- Q: Is a dedicated list type (`SubscriptionCollection`) needed for the subscription points? → A: No: the
  word "collection" means something else here, and the options already expose locked lists as plain
  `IList<T>` (`Converters`). The two points are `Observers` and `AsyncObservers`, lists of factories that
  each return an observer (or null to skip a document); the observable stays internal (developer).
- Q: Do the writers keep "Monitoring" and "Collection" in their names? → A: No: collections are a client's.
  They are bounded writers: `MonitoringCollectionStream` → `BoundedTelemetryStream`,
  `MonitoringCollectionPipeWriter` → `BoundedTelemetryPipeWriter`, `MonitoringCollectionOptions` →
  `TelemetryBounds`, `ICollectionWriter` → `IBoundedTelemetryWriter`, `SerializeOptions.DefaultCollectionOptions`
  → `DefaultBounds`; members unchanged. "Buffering" was considered and set aside: they pass bytes through, and
  the reading side already uses buffering (`PipeReaderBuffering`) (developer, during US5).
- Q: May factories be registered for specific telemetry types? → A: No, only `Telemetry` for now: an observer
  filters with `is` in one line; typed registration would bring rules (exact or derived types, ordering, the
  end still heard without any matching telemetry) for little gain, and an adapter can come later without
  changing the contract (developer).

## User Scenarios & Testing *(mandatory)*

The users of this feature are:

- a **client author** (the ADX client next) who adds an observer factory to the deserialize options
  and, in the observer, serializes telemetries into collections of its own, sealing them when the document
  ends
- a **developer** who deserializes documents as today and expects nothing to change unless they add an observer factory
- a **reader** of the documentation who needs to know when each observer method is called, in which order,
  and what the package does not do (collections, partitions, backpressure)

Reading behaviour is tested through the real XML format package (C3); the observer contracts that need no
document are tested in the core's tests.

### User Story 1 - Observe a document asynchronously (Priority: P1)

A client author adds an observer factory to the deserialize options' `AsyncObservers`. Each time a document is
deserialized asynchronously, the factory creates an observer for that deserialization. The observer hears
each telemetry before it is handed out, and, once the document has been read completely, that it completed.
The enumeration waits for each call to the observer before reading on.

**Why this priority**: It is the feature: a client can react to each telemetry and to the end of the document,
which is what collections need.

**Independent Test**: With an XML document of orders and lines and a recording asynchronous observer factory, enumerate
`DeserializeAsync` and check the observer was created once, heard every telemetry in read order before the
consumer got it, and heard completion once, after the last telemetry and before the enumeration returned.

**Acceptance Scenarios**:

1. **Given** an observer factory in `AsyncObservers`, **When** a document is deserialized asynchronously and
   enumerated to its end, **Then** the factory is asked once, its observer hears each telemetry in read
   order, and then completion, once.
2. **Given** the same, **When** the consumer receives a telemetry, **Then** the observer has already heard it.
3. **Given** an observer whose asynchronous call takes a while, **When** a telemetry is read, **Then** the
   next telemetry is not read until that call has finished.
4. **Given** no observer factory, **When** a document is deserialized, **Then** nothing changes from
   today.
5. **Given** the observer heard completion, **When** the consumer's loop ends, **Then** the enumeration has
   ended (completion is heard before `MoveNextAsync` returns false).

---

### User Story 2 - Ends other than completion (Priority: P1)

If the document cannot be read to its end (an exception from the document, a cancellation, the consumer
stopping its loop early, or the observer itself failing), the observer hears that the enumeration ended
without completing, so it can abandon what it was building (e.g. delete an unsealed file).

**Why this priority**: A client that only hears completion cannot tell a finished document from a failed one;
a partial document sent as complete misleads every query.

**Independent Test**: Through the XML package, end an enumeration four ways (a broken document, a
cancellation, a `break`, an observer that throws) and check the observer heard the matching end, once, and
never completion.

**Acceptance Scenarios**:

1. **Given** a document that fails part-way, **When** it is enumerated, **Then** the observer hears the
   error with the reading exception, and the exception reaches the consumer unchanged.
2. **Given** a cancellation during asynchronous reading, **When** the enumeration ends, **Then** the
   observer hears an error (a cancellation).
3. **Given** a consumer that stops early (`break`), **When** the enumerator is disposed, **Then** the
   observer hears the error with a stop exception deriving from `OperationCanceledException`, whose type
   and message say the consumer stopped before the source's end.
4. **Given** an observer whose call for one telemetry throws, **When** that telemetry is told, **Then**
   reading stops, every observer (the failing one included) hears the error with that exception, and it is
   rethrown to the consumer.
5. **Given** any end, **When** the enumerator is disposed afterwards, **Then** no observer hears a second
   end.

---

### User Story 3 - Observe a document synchronously (Priority: P2)

The same as Story 1 and 2 on the synchronous path (`Deserialize` over a string or memory), with
synchronous observers: the BCL's `IObserver<Telemetry>`, returned by a factory in the options'
`Observers`.

**Why this priority**: The synchronous overloads exist and are used in tests and small documents; observing
them is expected, but the asynchronous path is the client's.

**Independent Test**: The scenarios of Stories 1 and 2 on `Deserialize` with an `IObserver<Telemetry>`.

**Acceptance Scenarios**:

1. **Given** a factory in `Observers`, **When** a document is deserialized synchronously, **Then** its
   `IObserver<Telemetry>` hears each telemetry (`OnNext`) and the end (`OnCompleted` or `OnError`).
2. **Given** a factory in `AsyncObservers`, **When** a document is deserialized
   synchronously, **Then** it is refused before the first telemetry is read, with an exception saying
   asynchronous observers need `DeserializeAsync`.
3. **Given** a factory in each list, **When** a document is deserialized
   asynchronously, **Then** both observers hear each telemetry and the end, the synchronous one called in
   place.

---

### User Story 4 - Several observer factories and several documents (Priority: P2)

A client adds more than one factory (e.g. one observer writing collections, one counting telemetries
for diagnostics), and deserializes many documents with the same options, one after another or at the same
time. Each deserialization gets its own observers, created in list order and told in that order.

**Why this priority**: Clients rarely do one thing, and options are shared across documents; per-document
state must never cross documents.

**Independent Test**: Two factories, two documents (sequential, then concurrent) on one options instance:
four observers created, each hearing only its own document's telemetries and end.

**Acceptance Scenarios**:

1. **Given** two factories, **When** a document is deserialized, **Then** two observers are created, in
   list order, and each telemetry and the end are told to them in that order.
2. **Given** one options instance, **When** two documents are deserialized one after the other, **Then** each
   gets new observers, and no observer hears the other document.
3. **Given** one options instance, **When** two documents are deserialized at the same time, **Then** each
   enumeration's observers hear only their own document.
4. **Given** the options were used, **When** a factory is added, **Then** it is refused (options are
   read-only once used).
5. **Given** a factory that returns null for a deserialization, **When** it is deserialized, **Then** that
   deserialization behaves as without it.

---

### User Story 5 - A client's collections, as an example (Priority: P3)

The working example (C6): an observer, as a client would write it, serializes each StanForD Harvesting
telemetry of a masked sample as JSON Lines into a stream of its own per telemetry type, and on completion
seals them (the bounded writers' completion), or on an error abandons them. It shows that collections and
partitions are a client's, built from the package's pieces (observers, bounded writers), without the package defining them.

**Why this priority**: It proves the observer contract carries what collections need before the ADX client
builds on it; it needs Stories 1 and 2.

**Independent Test**: Run the masked samples through the example observer in StanForD's tests; compare each
stream's lines with the telemetries deserialized directly.

**Acceptance Scenarios**:

1. **Given** each masked sample, **When** it is deserialized with the example observer, **Then** there is one
   sealed stems stream and one sealed logs stream per document, and their lines equal the telemetries.
2. **Given** a sample cut short, **When** it is deserialized with the example observer, **Then** its streams
   are abandoned, not sealed.

---

### Edge Cases

- A document with no telemetries: the observer is created, hears no telemetry, and hears completion.
- A factory that throws: the deserialization fails before the first telemetry is read, with that exception;
  observers already created hear the error.
- An enumerable enumerated twice: refused as today, before any factory is asked.
- An observer that is also used by the consumer's loop (e.g. both serialize): nothing prevents it; the
  observer is told first.
- Telemetries kept by a policy and handed out as copies: the observer hears what the consumer gets, in the
  same order.
- The consumer never enumerates (creates the enumerable and drops it): no factory is called.

## Requirements *(mandatory)*

### Functional Requirements

**Contracts**

- **FR-001**: Synchronous observers MUST be the BCL's `IObserver<Telemetry>`. Forestry.Serialization MUST
  define an asynchronous observer (each telemetry, completion, an error, each awaitable and cancellable), in
  the shape of Orleans' `IAsyncObserver<T>`, without referencing Orleans or any other package (A1).
- **FR-002**: The deserialize options MUST hold two lists of observer factories, synchronous (`Observers`)
  and asynchronous (`AsyncObservers`), plain lists changed before the options are used and refused
  afterwards; each deserialization MUST call every factory, in list order, when enumeration starts, and
  observe with each observer returned (a factory returning null skips that deserialization). Observers are of
  `Telemetry`; there is no registration per telemetry type.

**Notifications**

- **FR-003**: Each telemetry MUST be told to every observer, in list order, before it is handed to the
  consumer; the enumeration MUST wait for each call before reading on.
- **FR-004**: When the source has been read completely, every observer MUST be told of completion, once,
  before the enumeration reports its end.
- **FR-005**: When the enumeration ends otherwise, every observer MUST be told the error, once, and never
  completion: an exception from reading as it is; a cancellation as the token's
  `OperationCanceledException`; a consumer stopping before the end (disposed early) as a stop exception
  deriving from `OperationCanceledException` that says so; an observer's failure as its exception, after
  which reading stops and the exception is rethrown to the consumer.
- **FR-006**: The synchronous enumeration MUST tell synchronous observers only, and refuse to start while
  `AsyncObservers` is not empty; the asynchronous enumeration MUST tell both, synchronous observers called
  in place.
- **FR-007**: With no observer factory, deserializing MUST behave exactly as before this feature.

**Scope**

- **FR-008**: Forestry.Serialization MUST NOT define collections, groupings, partitions, collection storage or
  backpressure; telemetries MUST NOT carry properties or be disposable.

**Documentation (D0)**

- **FR-009**: The package README MUST gain a how-to on observing a deserialization: adding an observer factory, the
  order and timing of calls, the ends, synchronous and asynchronous paths, and how a client builds
  collections (pointing to the example).
- **FR-010**: "Chunk" MUST be replaced by "collection" in the root README (Big data shape, Big data clients),
  the Forestry.Parquet and Forestry.StanForD.Harvesting READMEs, saying collections are a client's, built by
  observing deserialization; Parquet's *column chunk* and the XML reading buffer's chunks keep their names.
  The root README's deserialization step MUST no longer list "partitioning".

**Tests (C3, C4, A4)**

- **FR-011**: The observer contracts and options MUST be tested in the core's tests where no document is
  needed; notifications through the real XML enumerators in the XML package's tests; the example where XML,
  JSON Lines and StanForD are combined.

### Key Entities

- **Observer**: Hears one deserialization: each telemetry, then completion or an error; synchronous (the
  BCL's `IObserver<Telemetry>`) or asynchronous (the package's).
- **Observer factory**: Held by one of the options' two lists; returns an observer (or null) for each
  deserialization.
- **Stop exception**: Derives from `OperationCanceledException`; tells observers the consumer stopped before the
  source's end.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A client observes deserialization by adding one factory to one of the options' observer
  lists and writing one observer; nothing else in its reading code changes.
- **SC-002**: In every test, each observer hears every telemetry exactly once, in read order, and exactly one
  end.
- **SC-003**: Deserializing without observer factories takes no longer and allocates no more than before (within
  the performance gate's tolerance).
- **SC-004**: For every masked StanForD sample, the example observer's sealed streams hold 100% of the
  document's telemetries, one stream per telemetry type.
- **SC-005**: The default test run of the new tests finishes in under 10 seconds, without network access.

## Assumptions

- Observers receive the telemetry the consumer receives (the same instance, or the same copy).
- A deserialization is one document; a client wanting collections across documents does it in its own code.
- A convenience entry point that enumerates a document only to drive its observers (no consumer loop) may
  come later; today a client enumerates with an empty loop.
- Nothing is released from this package beyond previews, so changes to its public API are accepted.

## Out of scope

- Collections, groupings, partitions, collection storage, handlers and backpressure (the client's; ADX client
  spec, #147).
- State or properties on telemetries; disposable telemetries.
- Observing serialization.
- Changes to what the bounded writers (spec 004's collection writers, renamed) or format writers do.
