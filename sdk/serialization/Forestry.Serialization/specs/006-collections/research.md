# Research: Collections

Decisions for spec 006 (#141), numbered after spec 005's R58-R67 (R81 added during the review of the acceptance scenarios). Each is a proposal until the
developer confirms it (C5).

## The layer underneath

What already happens when a document is read and each telemetry serialized, and where collecting
plugs in (marked `+`):

```
await foreach (Telemetry t in DeserializeAsync(document, readOptions))   // FormatTelemetryAsyncEnumerator
│   TelemetryBuilder (one per enumeration) builds telemetries; DeserializeContext for its policies
│ + TelemetryEnumeration (one per enumeration), set on every telemetry it builds; copies keep it
│
├─ MoveNextAsync → true, t                       t.Enumeration: Running
│    await SerializeAsync(t, writeOptions)       + collecting: group (partition [, Stem]) → open collection?
│                                                +   no: store.OpenWrite → CreateCollectionStream → register
│                                                +   write t; IsFull? seal now (writer freed), hold
├─ MoveNextAsync → true, t' ...
├─ MoveNextAsync → false (source read)           + Enumeration.Complete: seal open, mark all ready,
│                                                +   hand each to handler.HandleAsync, in order
└─ DisposeAsync                                  + not completed? Enumeration.Abandon: delete all
```

**Worked example**: a document with 3 stems and 9 logs, `MaxTelemetries = 5`, no partition function,
**types separated** (as an external-table client sets; R71). With types mixed (the JSON Lines
default), the same document gives collections of 5, 5 and 2 telemetries in read order.

| Step | Stem collections | Log collections | Handler |
|---|---|---|---|
| stem 1, logs 1-3 | S1 open (1) | L1 open (3) | - |
| stem 2, logs 4-6 | S1 open (2) | L1 full at 5: sealed, held; L2 open (1) | - |
| stem 3, logs 7-9 | S1 open (3) | L2 open (4) | - |
| `MoveNext` false | S1 sealed | L2 sealed; L1, L2 ready | S1, L1, L2 |

Had the document failed at log 8: S1, L1 and L2 are deleted and the handler hears nothing (spec,
Clarifications: all together or not at all).

## R68 - The enumeration state on each telemetry

- **Decision**: A public sealed `TelemetryEnumeration`, created by `TelemetryBuilder` with each
  enumeration and set on every telemetry it constructs (`Telemetry.Enumeration`, public getter,
  internal setter). Telemetries handed out as shallow copies keep it (`MemberwiseClone`). It carries:
  - `State`: `Running`, `Completed` or `Abandoned`.
  - A property bag keyed by type, as System.ClientModel's `PipelineMessage`: `SetProperty(Type,
    object?)`, `TryGetProperty(Type, out object?)`. Collecting keeps its state under its own key.
  - Internal end callbacks, synchronous and asynchronous, for what registered with it (collecting).
  The enumerators end it: `MoveNext` returning false calls `Complete`; `Dispose` before that calls
  `Abandon`. An exception or cancellation from `MoveNext`, a `break`, or an exception in the loop body
  all reach `Dispose` without completion (`foreach` guarantees it). Ending twice does nothing.
- **Rationale**: The developer's model (spec, Clarifications): a telemetry acts like a
  `PipelineMessage`, with state whose lifetime is the enumeration's. A public bag lets later features
  (diagnostics, document identity) add state without new members; end callbacks stay internal until a
  second user needs them.
- **Alternatives considered**: Exposing `DeserializeContext` (it is the policies' working set, holds
  open telemetries, and is cleared at the end; mixing serialization's state into it couples the two);
  a context on the enumerable rather than each telemetry (lost when the developer chains enumerables);
  state in the options (shared, locked, and wrong for two enumerations at once).

## R69 - Telemetries without a deserialize enumeration

- **Decision**: The developer creates a `TelemetryEnumeration` (`TelemetryEnumeration.Begin()`),
  attaches hand-built telemetries to it (`Attach(telemetry)`, refused for a telemetry that already has
  one), serializes them as usual, and ends it with `Complete()`/`CompleteAsync()`; `Dispose` without
  completion abandons. Same lifecycle and the same code paths as a deserialize enumeration.
- **Rationale**: One concept instead of a separate "scope" (FR-009); tests in the core package need it
  anyway, since they have no format to read with (C3).
- **Alternatives considered**: A `CollectingScope` with its own `Serialize` (a second way to serialize);
  sealing on options disposal (options are shared and not disposable).

## R70 - Entry points

- **Decision**: Four overloads on `TelemetrySerialization`, without an output: `Serialize(Telemetry,
  SerializeOptions)`, `Serialize(IEnumerable<Telemetry>, SerializeOptions)`, `SerializeAsync(Telemetry,
  SerializeOptions, CancellationToken)`, `SerializeAsync(IAsyncEnumerable<Telemetry>, SerializeOptions,
  CancellationToken)`. They refuse options without `Collecting` set (`InvalidOperationException`), a
  telemetry without an enumeration, and one whose enumeration has ended. The overloads with an output
  are unchanged and never collect (FR-002, FR-002a).
- **Rationale**: Clarification Q3: a stream or pipe cannot be reused, so each collection needs its own
  output from the store; no output at the call site means collections.
- **Alternatives considered**: Ignoring a passed output when collecting (rejected by the developer).

## R71 - Collecting settings in the options

- **Decision**: `SerializeOptions.Collecting` (null by default: collections off), a sealed
  `CollectingOptions` with `Store` (required), `Handler` (default `CollectionHandler.Keep`),
  `PartitionKey` (`Func<Telemetry, string?>?`, null for one partition), `SeparateTelemetryTypes`
  (`bool?`: null lets the format decide, R75; `true` one collection per type; `false` mixed in
  serialize order, refused for a format with one schema per output), `Limits`
  (`MonitoringCollectionOptions`, default `SerializeOptions.DefaultCollectionOptions`) and
  `EndOfSourceSeals` (default true; false refused when the options lock). Locked with the options.
- **Rationale**: FR-001, FR-001a; SC-001 (store and handler, partition optional). Grouping is not
  storage (developer, 2026-12-01): what comes next may never store a collection, so mixing in call
  order is the default where the format allows it. `Limits` reuses spec 004's type
  so limits mean the same with or without collecting.
- **Alternatives considered**: Settings flat on `SerializeOptions` (five related members mixed with
  format settings).

## R72 - Collecting state per enumeration

- **Decision**: On a telemetry's first collecting serialize, the enumeration's bag gets a `Collector`
  (internal) under the options instance's key; it registers for the enumeration's end. It holds open
  collections in a dictionary keyed by group: (partition key) when types are mixed, (telemetry type,
  partition key) when separated; and a list of sealed, held
  collections. No locks: one enumeration, one consumer (constitution C8). Two options instances on one
  enumeration get two collectors.
- **Rationale**: State lives in the enumeration, never the options (C8 5.0.0); options stay shareable
  across concurrent enumerations (spec edge case).
- **Alternatives considered**: A static registry keyed by enumeration (leaks when an enumeration is
  never disposed).

## R73 - The collection store

- **Decision**: Abstract `CollectionStore` with synchronous and asynchronous members:
  `OpenWrite(CollectionKey)`, `Seal(key)`, `MarkReady(key)`, `Keep(key)`, `Delete(key)`,
  `OpenRead(key)` (a new readable stream each time), `GetLength(key)`, and `Recover()` (the ready,
  unhandled keys, after deleting the rest). Built in: `MemoryCollectionStore` (a dictionary of byte
  buffers and states; `Recover` returns nothing) and `FileCollectionStore(root)`: one folder per state,
  `open/`, `sealed/`, `ready/`, `kept/`, a state change being a rename within the root's volume
  (atomic); under each, `[{telemetry type}/]{partition key}/{key}{extension}` (the type folder only
  when types are separated), so `kept/` mirrors a blob layout. `Recover` deletes `open/` and `sealed/` (a document not completely read) and returns
  `ready/`. The client calls `Recover`/`RecoverAsync` with its handler at start; the store never calls
  a handler from its constructor.
- **Rationale**: FR-011 to FR-013 and the all-or-nothing clarification: a crash between seal and
  completion must not hand on part of a document, so "sealed" and "ready" are distinct on disk.
- **Alternatives considered**: A manifest file per collection (two writes per change, and a manifest
  out of step with its file after a crash); file name suffixes (change the names a blob path mirrors).

## R74 - Sealed collections and the handler

- **Decision**:
  - `SealedCollection` (sealed class, `IDisposable`, `IAsyncDisposable`): `Key`, `TelemetryTypes`
    (the types it holds, in order of first appearance), `PartitionKey`, `Format` (`CollectionFormat`: media type, file extension, content encoding),
    `Size` (stored bytes), `TelemetryCount`, `SealedAt`; `OpenRead`/`OpenReadAsync`; `Keep()`. Dispose
    deletes from the store unless kept; a handle never disposed keeps its bytes.
  - Abstract `CollectionHandler` with `Handle(SealedCollection)` and `ValueTask
    HandleAsync(SealedCollection, CancellationToken)` (clarification Q2); `CollectionHandler.Keep` is
    the default, keeping every collection.
  - At the enumeration's completion, collections are handed one at a time in sealing order, each
    awaited (backpressure, FR-015). A handler exception keeps that collection; the others are still
    handed on; afterwards the exception is rethrown (several: `AggregateException`) from the
    enumerator's `MoveNext` that completed the enumeration.
- **Rationale**: FR-014 to FR-017; the synchronous path calls `Handle`, the asynchronous one
  `HandleAsync`, chosen by the enumerator that ends the enumeration.
- **Alternatives considered**: `IObserver<SealedCollection>` (synchronous `OnNext`, no backpressure);
  stopping at the first handler exception (leaves the remaining ready collections unhandled until
  recovery).

## R75 - The collection writer and format hooks

- **Decision**: Collecting always writes through a `MonitoringCollectionStream` (both paths: `Stream`
  has asynchronous writes), created by a new `protected virtual MonitoringCollectionStream
  CreateCollectionStream(Stream stored, MonitoringCollectionOptions limits)` on `SerializeOptions`
  (default: a plain one over the stored stream), described by `protected virtual CollectionFormat
  CollectionFormat`, and constrained by `protected virtual bool HasOneSchemaPerOutput` (default
  false; Parquet's options will return true, so types are separated when the settings leave it
  open, and refused when they mix explicitly; FR-001a). JSON Lines overrides both: `SerializeJsonLinesOptions.Compression`
  (`None` default, `Gzip`) wraps the stored stream in a `GZipStream` under the collection stream, and
  the format is `application/jsonl`, `.jsonl` or `.jsonl.gz`, encoding `gzip`. Limits count the bytes
  the collection stream sees (uncompressed); `SizeIsCompressed` with gzip is refused for now.
  `MonitoringCollectionStream` gets `protected virtual long PendingBytes => 0`, added to
  `BytesWritten` by `IsFull`, for a format that buffers (Parquet's row group, FR-019).
- **Rationale**: One hook for compression and for format-specific writers; no `PipeWriter` path in
  collecting, since the store hands out streams. The schema rule belongs to the format: with Parquet
  storage and format intertwine, with JSON Lines they do not (developer, 2026-12-01).
- **Alternatives considered**: A collecting `PipeWriter` (adds a second path with nothing to gain);
  compression as a store concern (the format names the file and its encoding).

## R76 - Keys and names

- **Decision**: `CollectionKey`: telemetry type name (null when types are mixed), partition key (null
  or a path-safe text) and a unique part (`Guid.CreateVersion7()`, so keys sort by creation). File
  name `{type}-{unique}`, or `{unique}` when mixed, plus the format's extension. A partition key is refused if it is empty or holds characters invalid in
  a path segment (`/` allowed as a separator for nested folders, `..` refused).
- **Rationale**: Unique per collection (spec, Assumptions); deterministic names from document identity
  come later.

## R77 - Refusals and edge cases

- **Decision**: `InvalidOperationException` with a message naming the cause for: collecting overloads
  without `Collecting`; a telemetry without an enumeration; an ended enumeration; `EndOfSourceSeals`
  false; `SizeIsCompressed` with gzip; reading or deleting a deleted collection. A partition function's
  exception propagates unchanged from that serialize call. A telemetry larger than the target size gets
  a collection of its own (sealed after it, spec 004's boundary rule).
- **Rationale**: S1's spirit for writing: fail before writing part of an output.

## R78 - Documentation

- **Decision**: "Chunk" → "collection" in the root README (Big data shape, Big data clients), the
  Forestry.Parquet and Forestry.StanForD.Harvesting READMEs; "partitioning" removed from the root
  README's deserialization step. Forestry.Serialization's README section "Collections" (today about
  the collection writers) is rewritten as the how-to: switching collections on, the enumeration's
  lifetime, the handler's ownership, the stores, recovery, and what the package does not do; the
  collection writers move to a subsection. The JSON Lines README gains a Compression section.
  CHANGELOGs for both packages.
- **Rationale**: FR-020, FR-021, D0.

## R79 - Tests

- **Decision**:
  - Core (`Forestry.Serialization.Tests`): lifetime, refusals, limits, partitions, the memory store,
    the file store (in a temporary folder per test), the handler and recovery, through the string test
    format and `TelemetryEnumeration.Begin()` (C3: no format reads in the core's tests).
  - XML (`Forestry.Serialization.Xml.Tests`): the real enumerators end the enumeration: completed,
    exception from a broken document, `break`, cancellation; sync and async.
  - JSON Lines (`Forestry.Serialization.JsonLines.Tests`): gzip and format, lines equal to an
    uncompressed run.
  - StanForD (`Forestry.StanForD.Tests`): the masked samples into JSON Lines collections on the file
    store (US6, SC-002); real documents with `[RealDocumentFact]`.
  - Memory: a core test collecting a generated stream of telemetries shows memory does not grow with
    their number (SC-004, C8).
- **Rationale**: C3, C4 (shells first per story), C6 (the StanForD example before performance work).

## R81 - Several telemetry types in one output

- **Decision**: Collecting relies on serializing writing each telemetry by its own type definition
  into the same output, as `Serialize(IEnumerable<Telemetry>, Stream, …)` already does (definition
  looked up per telemetry). A test in the core (string test format) and one in JSON Lines check a mixed
  output reads back telemetry by telemetry; the Output definition (constitution 5.0.0) now allows it.
- **Rationale**: The Output definition used to promise one type per output; nothing in the writers
  depended on it, but nothing tested the opposite either.

## R80 - Order of work

- **Decision**: US1 (with the memory store, `TelemetryEnumeration` and the overloads) → US2 (abandon,
  including the XML enumerators) → US3 (handler ownership) → US4 (file store, recovery) → US5 (explicit
  enumerations; most of it already exists after US1, its tests close it) → US6 (JSON Lines gzip and the
  StanForD example) → documentation.
- **Rationale**: Each story is testable on its own; the file store waits until the lifecycle is right
  in memory.
