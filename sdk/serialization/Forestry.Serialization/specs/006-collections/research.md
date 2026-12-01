# Research: Collections

Decisions for spec 006 (#141), numbered after spec 005's R58-R67. Reworked 2026-12-01 during the
review of the acceptance scenarios (groupings, factories, the document's set). Each is a proposal
until the developer confirms it (C5).

## The layer underneath

What already happens when a document is read and each telemetry serialized, and where collecting
plugs in (marked `+`):

```
await foreach (Telemetry t in DeserializeAsync(document, readOptions))   // FormatTelemetryAsyncEnumerator
│   TelemetryBuilder (one per enumeration) builds telemetries; DeserializeContext for its policies
│ + TelemetryEnumeration (one per enumeration, Id), set on every telemetry it builds; copies keep it
│
├─ MoveNextAsync → true, t                       t.Enumeration.State: Running
│    await SerializeAsync(t, writeOptions)       + TelemetryCollectionSet in t.Enumeration (typed key), created once
│                                                + group = Grouping.GroupOf(t); accepts t's exact type?
│                                                + group's open collection? no: Factory.Create(group, seq)
│                                                +   write t; full? seal now (writer freed), keep in set
├─ MoveNextAsync → true, t' ...
├─ MoveNextAsync → false (source read)           + seal open collections; factory marks the set ready;
│                                                +   Handler.HandleAsync(the document's TelemetryCollectionSet)
└─ DisposeAsync                                  + not completed? delete every collection of the set
```

**Worked example**: a document with 3 stems and 9 logs, `MaxTelemetries = 5`.

| Grouping | Collections in the document's set | Handler |
|---|---|---|
| `Any` (JSON Lines default) | collection.1 (5: stem, logs…), collection.2 (5), collection.3 (2), in read order | the set, once, after `MoveNext` returns false |
| `FromType` (Parquet default) | Stem.1 (3), Log.1 (5), Log.2 (4) | the same |

Had the document failed at log 8: every collection created so far is deleted and the handler receives
nothing.

## R68 - The enumeration state on each telemetry

- **Decision**: A public sealed `TelemetryEnumeration`, created by `TelemetryBuilder` with each
  enumeration and set on every telemetry it constructs (`Telemetry.Enumeration`, public getter,
  internal setter); telemetries handed out as shallow copies keep it (`MemberwiseClone`). It has:
  - `Id`: a version 7 GUID, so enumerations sort by start; factories use it to keep documents apart.
  - `State`: `Running`, `Completed` or `Abandoned`.
  - Named, typed values, as .NET's `HttpRequestOptions`: `EnumerationPropertyKey<T>(string name)`,
    `Set<T>(key, value)`, `TryGetValue<T>(key, out T value)`. Collecting keeps the document's
    `TelemetryCollectionSet` there.
  - Internal end callbacks, synchronous and asynchronous.

  The enumerators end it: `MoveNext` returning false completes it; `Dispose` before that abandons it.
  An exception or cancellation from `MoveNext`, a `break`, or an exception in the loop body all reach
  `Dispose` without completion (`foreach` guarantees it). Ending twice does nothing.
- **Rationale**: The developer's model: a telemetry acts like a `PipelineMessage`, with state whose
  lifetime is the enumeration's. Named, typed keys return values without a cast and let two features
  keep values of one type apart (developer, 2026-12-01). The values live on the enumeration, reached
  through `telemetry.Enumeration`, so it is visible that every telemetry of the document shares them.
- **Alternatives considered**: `Type` keys as `PipelineMessage` (a cast on every read, one value per
  type); a `SetProperty` on `Telemetry` (reads as if each telemetry had its own); exposing
  `DeserializeContext` (the policies' working set, cleared at the end); state in the options (shared,
  locked, wrong for two enumerations at once).

## R69 - Telemetries without a deserialize enumeration

- **Decision**: `TelemetryEnumeration.Begin()` creates one; `Attach(telemetry)` sets it on a hand-built
  telemetry (refused when it already has one); `Complete()`/`CompleteAsync()` end it as a completed
  document; `Dispose`/`DisposeAsync` without completion abandon it.
- **Rationale**: One concept, the same code paths as a deserialize enumeration (FR-014); the core's
  tests need it, having no format to read with (C3).

## R70 - Entry points

- **Decision**: Four overloads on `TelemetrySerialization`, without an output: `Serialize(Telemetry,
  SerializeOptions)`, `Serialize(IEnumerable<Telemetry>, SerializeOptions)`, `SerializeAsync(Telemetry,
  SerializeOptions, CancellationToken)`, `SerializeAsync(IAsyncEnumerable<Telemetry>, SerializeOptions,
  CancellationToken)`. They refuse options without `Collecting`, a telemetry without an enumeration, and
  one whose enumeration has ended. The overloads with an output are unchanged and never collect.
- **Rationale**: Clarification Q3: a stream or pipe cannot be reused, so each collection needs its own
  buffer; no output at the call site means collections.

## R71 - Collecting settings

- **Decision**: `SerializeOptions.Collecting` (null: collections off), a sealed `CollectingOptions`:
  `Factory` (required), `Grouping` (null: the format's default, R76), `Handler` (default
  `TelemetryCollectionHandler.Keep`), `Limits` (`TelemetryCollectionLimits`, null:
  `SerializeOptions.DefaultCollectionLimits`), `EndOfSourceSeals` (default true; false refused when
  the options lock). Locked with the options.
- **Rationale**: FR-001; SC-001 (one required setting). Grouping, buffering and handling are three
  settings because they vary independently (developer, 2026-12-01: grouping is not storage).

## R72 - Groupings and groups

- **Decision**:
  - `TelemetryCollectionGrouping` (abstract): `TelemetryCollectionGroup GroupOf(Telemetry telemetry)`; built in `Any`
    (one group named `collection`, any type) and `FromType` (one group per exact type, named after the
    type's name, accepting only it). Custom groupings subclass it.
  - `TelemetryCollectionGroup` (sealed, value equality on name, types and holes): `Name` (path-safe: letters,
    digits, `-`, `_`, `.`, `=`, and `/` between non-empty segments; no `..`), `TelemetryTypes`
    (`IReadOnlyList<Type>`, empty: any), `Accepts<T>()`/`Accepts(Type)` comparing the exact type,
    `Holes` (`IReadOnlyList<TelemetryCollectionGroupHole>`, empty for the built-ins).
  - `TelemetryCollectionGroupHole` (record): `Format` (after `:`, null for none), `Text` (formatted,
    invariant culture), `ValueType`.
  - `TelemetryCollectionGroupKey<TTelemetry>` (developer, 2026-12-01): declared once with a
    `TelemetryCollectionGroupKeyFormatter<TTelemetry>`, e.g.
    `new((stem, key) => key.Write($"{stem.HarvestingCreationTime:yyyy-MM}/{stem.OperationalContractNumber}"))`.
    `TelemetryCollectionGroupKeyWriter.Write` takes a custom interpolated string handler
    (`TelemetryCollectionGroupKeyHandler`, as `MemoryExtensions.TryWrite`'s): literals and values are
    written into the writer's reused `char` buffer, values through `ISpanFormattable` with the invariant
    culture, each hole recorded. `GroupOf(telemetry)` looks the written text up in a
    `Dictionary<string, TelemetryCollectionGroup>` through `GetAlternateLookup<ReadOnlySpan<char>>()`:
    a hit allocates nothing; a miss creates the string and the group (accepting exactly `TTelemetry`)
    once. The text is the identity, so the format reduces the value (`yyyy-MM` puts every day of a month
    in one group). The writer is a class, one per thread (`[ThreadStatic]`), since `GroupOf` formats
    synchronously; a `ref struct` writer passed into its own handler breaks C#'s ref-safety rules
    (CS8350, tried 2026-12-01).
  - Serializing refuses a telemetry whose exact type its group does not accept, before writing it.
- **Rationale**: FR-004 to FR-007. A key reads as the path it produces, its format reduces values, and
  groups are cached by text; holes give a format (Parquet's footer) or a client (ADX partition paths and
  columns, #147) what formed a group, without the package knowing partitions. An interpolated string
  cannot tell which member filled a hole, so the client names holes as it declared them. Exact types:
  a collection of Biometria stems (deriving from `Stem`) has another schema than one of `Stem`s.
- **Alternatives considered**: An opaque string (nothing tells a format or client what is in it); a
  partition key and a "separate types" flag (two half-concepts; rejected by the developer); a record
  of member name, a "form" word (`month`) and value (a word less precise than a format string, and no
  caching); a key per member typed by its value (`TelemetryCollectionGroupKey<T>` with a non-generic
  base: several keys per group, and the identity question of value versus text); an attribute on the
  telemetry's members (later, with #147: the classes are often not the client's).

## R73 - The document's collections in the enumeration

- **Decision**: On a telemetry's first collecting serialize, a `TelemetryCollectionSet` set is created and kept in
  the enumeration under an internal typed key per options instance. It holds, in creation order, every
  collection of the document; internally the open collection and next sequence per group. It registers
  for the enumeration's end: completed → seal the open ones, ask the factory to mark the set ready, hand
  it to the handler; otherwise → delete them all. Public: `EnumerationId`, `Groups`, `InGroup(group)`,
  `Count`, `Size`, enumerable over its collections, `KeepAll()`, `DeleteAll()` (and async). No locks:
  one enumeration, one consumer (C8).
- **Rationale**: FR-008 to FR-012; "only whole documents are taken in".
- **Alternatives considered**: An internal collector (before the rework): the set is what the handler
  needs anyway, so it is public.

## R74 - Collections and factories

- **Decision**:
  - `TelemetryCollection` (abstract): `Group`, `Sequence`, `TelemetryTypes` (exact types contained, in order of
    first appearance), `Contains<T>()` (exact type), `Count`, `CountOf<T>()`, `BytesWritten`, `Size`,
    `Format`, `State` (`Open`, `Sealed`, `Ready`, `Kept`, `Deleted`), `SealedAt`; `OpenRead`/
    `OpenReadAsync` (a new readable stream each time, length known: `Size`), `Keep`/`KeepAsync`,
    `Delete`/`DeleteAsync`. A factory's collection implements protected abstract members to open its
    buffer for writing, open it for reading, and keep and delete it.
  - `TelemetryCollectionFactory` (abstract): `Create(TelemetryEnumeration, TelemetryCollectionGroup, int sequence,
    TelemetryCollectionFormat)` and its async form; `MarkReady(TelemetryCollectionSet)`/async (a crash after this hands the
    set on at recovery); `Recover(TelemetryCollectionHandler)`/`RecoverAsync`.
  - `MemoryTelemetryCollectionFactory`: buffers in memory; `Recover` finds nothing.
  - `FileTelemetryCollectionFactory(root)`: `pending/{enumeration id}/` while the document is read; at
    completion a manifest `collections.json` (groups with types and holes, collections with sequence,
    types, counts, sizes, format, sealed time) is written and the folder renamed to `ready/{id}/`
    (atomic within the root's volume); a kept collection moves to `kept/{id}/`; files are named
    `{group name}.{sequence}{extension}`, a group name's `/` segments as folders. `Recover` deletes
    `pending/`, rebuilds each `ready/` set from its manifest for the handler, and leaves `kept/`. The
    client calls `Recover` at start; a factory never calls a handler from its constructor.
- **Rationale**: FR-016 to FR-018, the developer's recap (a factory creates an abstract collection that
  points to a buffer, with metadata and a state). The manifest is what keeps groups' types and holes (a hole's value type by its assembly-qualified name)
  across a crash; System.Text.Json is in the shared framework (A1).
- **Alternatives considered**: A store plus a separate handle (two objects for one thing); one folder
  per collection state (a set would be split across folders).

## R75 - The handler

- **Decision**: `TelemetryCollectionHandler` (abstract): `Handle(TelemetryCollectionSet)` and `ValueTask
  HandleAsync(TelemetryCollectionSet, CancellationToken)`; `TelemetryCollectionHandler.Keep` (default) keeps every
  collection. The enumeration's synchronous end calls `Handle`, its asynchronous end `HandleAsync`, and
  waits (backpressure). A handler's exception keeps every collection not already deleted, then is
  rethrown from the `MoveNext` (or `Complete`) that ended the enumeration. Collections the handler
  neither keeps nor deletes stay where they are (losing data is worse than leaking a file); the file
  factory's next `Recover` hands them on again.
- **Rationale**: FR-019 to FR-021; one call per document matches "all together or not at all"
  (developer, 2026-12-01).
- **Alternatives considered**: One call per collection (the handler would have to collect them again
  to know the document is complete); `IObserver` (no backpressure).

## R76 - Format hooks

- **Decision**: On `SerializeOptions`, protected virtual:
  - `TelemetryCollectionGrouping DefaultGrouping` (`Any`; `FromType` when `RequiresSingleTelemetryType`).
  - `bool RequiresSingleTelemetryType` (false; Parquet's options later true, since Parquet has one
    schema per output; named after what it does to collections, developer). Then a group accepting other
    than exactly one type is refused when its first collection would be created.
  - `TelemetryCollectionStream CreateCollectionStream(Stream buffer, TelemetryCollectionGroup group,
    TelemetryCollectionLimits limits)` (a plain one over the buffer): the format sees the group.
  - `TelemetryCollectionFormat CollectionFormat` (`application/octet-stream`, no extension, no encoding).

  JSON Lines: `SerializeJsonLinesOptions.Compression` (`None` default, `Gzip`): a `GZipStream` under the
  collection stream; format `application/jsonl`, `.jsonl` or `.jsonl.gz`, encoding `gzip`.
  `SizeIsCompressed` with gzip is refused for now (limits count the uncompressed bytes the collection
  stream sees). `TelemetryCollectionStream` gets `protected virtual long PendingBytes => 0`, added to
  `BytesWritten` by `IsFull` (FR-023).
- **Rationale**: FR-006, FR-022, FR-023: with Parquet storage and format intertwine, with JSON Lines
  they do not (developer, 2026-12-01), so the format states its rule and default.

## R77 - Names

- **Decision**: A collection's file or blob name is `{group name}.{sequence}{extension}` (e.g.
  `Stem.1.parquet`, `collection.1.jsonl`); the factory keeps documents apart (the file factory by the
  enumeration's folder).
- **Rationale**: The developer's examples; deterministic per document once a document identity exists.

## R78 - Refusals and edge cases

- **Decision**: `InvalidOperationException` with a message naming the cause for: collecting overloads
  without `Collecting`; a telemetry without an enumeration; an ended enumeration; a telemetry its group
  does not accept; a group accepting several types with a format requiring a single telemetry type (`RequiresSingleTelemetryType`); `EndOfSourceSeals` false;
  `SizeIsCompressed` with gzip; reading a deleted collection. `ArgumentException` for a group name that
  is not path-safe. A grouping's exception propagates unchanged from that serialize call. A telemetry
  larger than the target size gets a collection of its own (spec 004's boundary rule).
- **Rationale**: S1's spirit for writing: fail before writing part of an output.

## R79 - Documentation

- **Decision**: "Chunk" → "collection" in the root README (Big data shape, Big data clients), the
  Forestry.Parquet and Forestry.StanForD.Harvesting READMEs; "partitioning" removed from the root
  README's deserialization step; "one telemetry type per file" reworded as the grouping an
  external-table client chooses (`FromType`). Forestry.Serialization's README section "Collections" is
  rewritten as the how-to (switching on, groupings and groups, collections and factories, the
  enumeration's lifetime, the handler, recovery, what the package does not do), with the collection
  writers as a subsection. The JSON Lines README gains a Compression section. CHANGELOGs for both.
- **Rationale**: FR-024, FR-025, D0.

## R80 - Tests

- **Decision**:
  - Core (`Forestry.Serialization.Tests`): lifetime, groupings and groups, refusals, limits, the memory
    and file factories (a temporary folder per test), recovery and the handler, through the string test
    format and `TelemetryEnumeration.Begin()` (C3).
  - XML (`Forestry.Serialization.Xml.Tests`): the real enumerators end the enumeration: completed,
    exception from a broken document, `break`, cancellation; sync and async.
  - JSON Lines (`Forestry.Serialization.JsonLines.Tests`): gzip and format; a mixed collection reads
    back line by line (R81).
  - StanForD (`Forestry.StanForD.Tests`): the masked samples into JSON Lines collections on the file
    factory, `Any` and `FromType` (US6, SC-002); real documents with `[RealDocumentFact]`.
  - Memory: collecting a generated stream of telemetries does not grow memory with their number
    (SC-004, C8).
- **Rationale**: C3, C4 (shells first per story), C6.

## R81 - Several telemetry types in one output

- **Decision**: Collecting relies on serializing writing each telemetry by its own type definition into
  the same output, as `Serialize(IEnumerable<Telemetry>, Stream, …)` already does. A core test (string
  test format) and a JSON Lines test check a mixed output reads back telemetry by telemetry; the
  Output definition (constitution 5.0.0) now allows it.
- **Rationale**: The Output definition used to promise one type per output; nothing tested the
  opposite.

## R83 - Names

- **Decision**: The collecting types are prefixed with Telemetry (`TelemetryCollection`,
  `TelemetryCollectionGroup`, `TelemetryCollectionGroupHole`, `TelemetryCollectionGroupKey<TTelemetry>`, `TelemetryCollectionGrouping`,
  `TelemetryCollectionSet`, `TelemetryCollectionFactory`, `MemoryTelemetryCollectionFactory`,
  `FileTelemetryCollectionFactory`, `TelemetryCollectionHandler`, `TelemetryCollectionState`,
  `TelemetryCollectionFormat`); `CollectingOptions` and `Forestry.Serialization.Collecting` stay. Spec
  004's writers are renamed with them: `MonitoringCollectionStream` → `TelemetryCollectionStream`,
  `MonitoringCollectionPipeWriter` → `TelemetryCollectionPipeWriter`, `MonitoringCollectionOptions` →
  `TelemetryCollectionLimits`, `SerializeOptions.DefaultCollectionOptions` → `DefaultCollectionLimits`;
  `ICollectionWriter` keeps its name. The README, CHANGELOG and tests that name them follow; spec 004's
  documents keep the old names as history.
- **Rationale**: `Collection` is too close to `System.Collections` and too generic (developer,
  2026-12-01); one prefix for one idea, and nothing is released, so the rename is cheap now.
- **Alternatives considered**: Keeping the Monitoring prefix on the writers (two prefixes for one idea).

## R82 - Order of work

- **Decision**: US1 (enumeration state, groupings, the memory factory, the set, the overloads) → US2
  (deletion, the XML enumerators) → US3 (handler ownership) → US4 (file factory, manifest, recovery) →
  US5 (explicit enumerations; mostly there after US1) → US6 (JSON Lines gzip and the StanForD example)
  → documentation.
- **Rationale**: Each story is testable on its own; the file factory waits until the lifecycle is right
  in memory.
