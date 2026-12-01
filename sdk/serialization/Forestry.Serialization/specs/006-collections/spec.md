# Feature Specification: Collections

**Feature Branch**: `serialization-006-collections`

**Created**: 2026-12-01

**Status**: Draft

**Input**: User description: "Spec 006 for Forestry.Serialization: collections (GitHub issue #141, as
rewritten 2026-12-01). Telemetries are serialized into collections switched on and set in
SerializeOptions (store, handler, partition function, end-of-source seals default true). A collection
belongs to one deserialize enumeration (one document): Serialize registers it with the enumeration's
state shared by all its telemetries; the enumeration's end seals (source completely read) or abandons
(exception, early dispose). Opened lazily per telemetry type x partition key, sealed early on IsFull,
built on the existing MonitoringCollectionStream/PipeWriter. Collection store abstraction (file,
memory). At the seal the writer is freed and a sealed collection handle goes to an async collection
handler (owns the stored bytes: dispose deletes, Keep keeps; default keep). Telemetries without
enumeration state seal explicitly. Docs: chunk -> collection. Uploading (ADX, System.ClientModel) and
partition metadata (#147) are out of scope." Source: GitHub issue
ForestryAI/forestry-sdk-for-net#141, rewritten with the developer on 2026-12-01 after Forestry.Core
spec 001 (#171) replaced Core's own pipe with System.ClientModel. Reworked the same day while
reviewing the acceptance scenarios: grouping, collection factories and the document's collections
handed on as one set (see Clarifications).

## Driving needs

- **Telemetries become big data in collections** (developer, 2026-11-25): not one output per
  telemetry or per call, but collections a big data resource or anything else can take in.
- **Grouping is not storage** (developer, 2026-12-01): which telemetries go together (all of them in
  call order, or one telemetry type each, or by members of the telemetries) is one concern; where
  their bytes live (memory, file) is another; what happens next (kept, uploaded, never stored) is a
  third. A format whose design needs one schema per output (Parquet) groups by type by default.
- **No partitions in Forestry.Serialization** (developer, 2026-12-01): partitions are a big data
  resource's concept. The package offers groups, which can say which members defined them; a client
  turns that into partitions (#147).
- **Intuitive to a developer** (developer, 2026-12-01): serializing keeps the handshake of
  deserializing (a format, its options, a stream or a pipe). Collections are switched on and set in
  the base serialize options; a developer enumerates telemetries and serializes each one, and never
  starts, manages or flushes a collection. An ADX client's defaults are rarely adjusted.
- **The enumeration decides the lifetime** (developer, 2026-12-01): a telemetry is an entry in a
  collection. The state shared by all telemetries of one deserialize enumeration holds the document's
  collections, and the enumeration's end (the source completely read, or not) decides whether they
  are handed on or deleted. No serialize call can know it is the last; the enumeration's state does.
- **Only whole documents are taken in** (developer, 2026-12-01): a document's collections are handed
  on together, once the document has been read completely, or not at all.
- **Collecting is not sending** (developer, 2026-12-01): what happens to the document's collections
  is a handler's concern; the ADX client's handler is its own spec.

## What exists today

Found while specifying (code read 2026-12-01):

- **Serializing** (spec 004, #137): `TelemetrySerialization.Serialize`/`SerializeAsync` write one
  telemetry or an enumerable of telemetries to a `Stream` or `PipeWriter` the caller hands in, through
  the format's `TelemetryWriter` from the options (JSON Lines, spec 005, #138). The output is flushed,
  never disposed or completed. Each telemetry is written by its own type definition.
- **Collection writers** (spec 004): `MonitoringCollectionStream` and `MonitoringCollectionPipeWriter`
  share `ICollectionWriter` (`Options`, `Sequence`, `BytesWritten`, `IsFull`); `Serialize` raises
  `Sequence` after each whole telemetry when its output is one. Completing one is its end, with a
  protected `OnCompleted(exception)` hook. `MonitoringCollectionOptions` holds `TargetSize`,
  `MaxTelemetries`, `SizeIsCompressed`, `LeaveOpen` and buffering; `SerializeOptions.DefaultCollectionOptions`
  holds a default. Nothing opens, seals or hands on a collection: that was left to "whoever collects"
  (#141). This feature renames them `TelemetryCollectionStream`, `TelemetryCollectionPipeWriter`,
  `TelemetryCollectionLimits` and `DefaultCollectionLimits` (see Clarifications).
- **Deserialize enumerations** (specs 002, 003): every `Deserialize`/`DeserializeAsync` overload reads
  one document. Its enumerator has two ends: `MoveNext` returning false once the source is completely
  read, and `Dispose` (always called by `foreach`, also after a `break` or an exception). Its
  `DeserializeContext` is shared by the enumeration's policies only; consumers get plain telemetries,
  the original or a shallow copy.
- **`Telemetry.Is<T>()`** follows C#'s `is`: true for `T` and for classes deriving from it.
- **Constitution 4.0.1**: C8 says serializing "holds no state of its own" and that state across calls
  "lives in an opt-in collection writer owned by whoever collects"; the Output definition says
  "collections, partitions and storage are decided outside the package (#141)" and "one telemetry
  type per output". This feature moves collecting into the package, so these are amended
  (constitution 5.0.0, see Clarifications).

## Clarifications

### Session 2026-12-01 (from the conversation on #141)

- Q: Where do collections live? → A: In Forestry.Serialization, next to the collection writers;
  Forestry.Core stays System.ClientModel only, and Forestry.Serialization takes no dependency on Core
  or System.ClientModel. The handler is the seam (developer).
- Q: Does a collection span documents? → A: No (option A): the end of the source ends the document's
  collections. Replay is per document. Collections spanning documents ("end of source seals" off) come
  later, with a maximum age (developer).
- Q: Is a pipeline policy, an observable or the client the owner of a collection? → A: The
  enumeration's state, shared by all telemetries of one deserialize enumeration and ended by it
  (developer).
- Q: Does a collection seal itself after a quiet interval? → A: No. The enumeration's end is explicit;
  a timer would race with writing and could seal half a document (developer).
- Q: Does the constitution change? → A: Yes (Q1, option A): C8 and the Output and Collection
  definitions are amended so collecting is in the package. A telemetry acts like System.ClientModel's
  `PipelineMessage`, carrying state that whoever handles it can read and add to, but that state's
  lifetime is the deserialize enumeration's. Serializing calls stay stateless; MAJOR, 5.0.0
  (developer).
- Q: Are collections on the synchronous path too? → A: Yes (Q2, option B): the handler has a
  synchronous and an asynchronous method, as System.ClientModel's policies have `Process` and
  `ProcessAsync`; the synchronous path calls the synchronous one. Leaving synchronous out would leave
  developers wondering why (developer).
- Q: Which entry points serialize into collections? → A: New overloads without an output (Q3, option
  A), used only with collections; the existing overloads keep their output. A stream or pipe cannot be
  reused (written, then emptied to start again), so each collection needs its own buffer (developer).

### Session 2026-12-01 (/speckit-clarify)

- Q: When a collection is sealed early because it is full and the same document later fails, is it
  still handed on? → A: No (option A): a full collection is sealed at once (its writer freed) but
  handed on only when the enumeration completes; if the enumeration fails, all of the document's
  collections are deleted. A document's collections are handed on all together or not at all. A
  setting to hand full collections on at once may come later (developer's gut feeling).

### Session 2026-12-01 (review of the acceptance scenarios)

- Q: Why are Stem and Log telemetries in two collections when a collection keeps serialize order? →
  A: They need not be. Grouping is not storage: by default (JSON Lines) all telemetries go into one
  group in call order; grouping by telemetry type is one built-in choice, and the default of a format
  with one schema per output (Parquet) (developer).
- Q: Does the package know partitions? → A: No. It offers a **grouping** that puts each telemetry in a
  **group**: a group has a name, the telemetry types it accepts, and the members (with their values)
  that defined it, if any. The package's groupings are `Any` (one group, any type) and `FromType`
  (one group per type); groupings by members are custom, e.g. a client's partitions (#147)
  (developer).
- Q: What is a group, and what is a collection? → A: A group says what may go in and why; a collection
  is one buffer of a group, and says what did go in (types, counts, bytes). A group fills more than one
  collection when limits are reached (sequence 1, 2, …). Totals per group come from the document's set
  of collections (developer).
- Q: Does "contains a type" include derived types? → A: No: a collection's `Contains<T>()` and a group's
  `Accepts<T>()` compare the exact type, so with an abstract `Animal` and a concrete `Dog`,
  `Contains<Animal>()` is false when only dogs were written (unlike `Telemetry.Is<T>()`) (developer).
- Q: Who creates collections, and where is a collection kept until the document is read? → A: A
  **collection factory** in the options creates collections (each pointing to its buffer, with its
  metadata and state): memory or file built in. Grouping and factories are separate settings, so any
  grouping works with any factory. The document's collections are kept in the enumeration's state, under
  a named, typed key (as .NET's `HttpRequestOptionsKey<T>`), until the enumeration ends (developer).
- Q: How does a client say which members form a group, and how are groups cached? → A: With a group
  key typed by the telemetry, `TelemetryCollectionGroupKey<TTelemetry>`, declared once with an
  interpolated string over the telemetry's members (e.g.
  `(stem, key) => key.Write($"{stem.HarvestingCreationTime:yyyy-MM}/{stem.OperationalContractNumber}")`);
  the format in the interpolation reduces the value (every day of a month writes `2026-11`), the
  written text is the group's identity and name, and the key caches groups by text. Replaces a record
  of member name, "form" word and value. An attribute declaring keys on a developer's own classes may come later, with
  #147 (developer, review of US1's surface; tried 2026-12-01: a `ref struct` writer broke C#'s
  ref-safety rules, so the writer is a class reused per thread).
- Q: Should a group record the holes of its key (format, text, value type)? → A: No: the written name
  is the group's identity, as the opaque name first discussed, now formatted from the telemetry. What is
  in a collection is told by its types and counts; ADX external tables read partition values from the
  blob path (the name); a client declared its key and knows its layout. A group is a name and its
  accepted types (developer, review of US1's surface).
- Q: Is `HasOneSchemaPerOutput` a good name for the format's rule? → A: No: it leans towards the
  format, not collections. `RequiresSingleTelemetryType`: the format requires each collection to hold
  a single telemetry type; one schema per output (Parquet) stays the reason, in its documentation
  (developer, review of US1's surface).
- Q: Does the handler get one collection at a time? → A: No: it gets the document's **set** of
  collections at once, after the document has been read completely, matching "all together or not at
  all" (developer).
- Q: Are `Collection` and `CollectionGroup` good names? → A: No: too close to `System.Collections` and
  too generic. The family is prefixed with Telemetry: `TelemetryCollection`, `TelemetryCollectionGroup`
  (and its key), `TelemetryCollectionGrouping`, `TelemetryCollectionSet` (the document's set),
  `TelemetryCollectionFactory` (memory and file), `TelemetryCollectionHandler`,
  `TelemetryCollectionState`, `TelemetryCollectionFormat`; `CollectingOptions` and the namespace
  `Forestry.Serialization.Collecting` keep theirs, naming the act. Spec 004's writers are renamed with
  them, while nothing is released: `MonitoringCollectionStream` → `TelemetryCollectionStream`,
  `MonitoringCollectionPipeWriter` → `TelemetryCollectionPipeWriter`, `MonitoringCollectionOptions` →
  `TelemetryCollectionLimits`, `SerializeOptions.DefaultCollectionOptions` → `DefaultCollectionLimits`
  (developer).

## User Scenarios & Testing *(mandatory)*

The users of this feature are:

- a **developer** who deserializes documents and serializes each telemetry with collections switched
  on, expecting each document's telemetries collected (by the grouping chosen) without managing them
- a **client author** (the ADX client next) who writes a grouping (e.g. by members, for partitions)
  and a handler that takes a document's collections and sends them, and needs to know what each
  collection holds and when its bytes can go
- an **operator** of a client that crashed, who expects no finished document to be lost and no part of
  a document to be sent
- a **reader** of the documentation who needs to know what a group and a collection are, when they
  end, and what the package does not do (send, partition, compact)

Serializing is still tested in the package's own tests through the string test format (C3); the JSON
Lines package tests its own collecting, and the StanForD samples make the working example (C6).

### User Story 1 - A document's telemetries become its collections (Priority: P1)

A developer switches collections on in the serialize options with a collection factory, then
enumerates a document's telemetries and serializes each one. The grouping puts each telemetry in a
group: by default (JSON Lines) one group holding every telemetry in call order; with `FromType`, one
group per telemetry type. A group's collection is created on its first telemetry, and another follows
when it is full. When the document has been read completely, the handler receives the document's set
of collections, once.

**Why this priority**: It is the feature: telemetries become big data ready collections without the
developer managing them.

**Independent Test**: With the memory factory and a recording handler, deserialize a small document
with two telemetry types, serialize each telemetry, and check that the handler received, after the
enumeration ended and not before, one set holding one collection in call order; then with `FromType`,
one collection per type.

**Acceptance Scenarios**:

1. **Given** collections switched on with the default grouping and telemetries serialized in the order
   stem 1, log 1, log 2, stem 2, log 3, **When** the enumeration ends normally, **Then** the handler
   receives one set holding one collection with those telemetries in that order; it contains `Stem`
   and `Log`, with a count of 5 (2 stems, 3 logs) and its size.
2. **Given** the same with the `FromType` grouping, **When** the enumeration ends normally, **Then**
   the set holds two collections: group Stem (stem 1, stem 2) and group Log (log 1, log 2, log 3), each
   in call order with its counts and size.
3. **Given** a custom grouping that puts logs in groups named by an interpolated key on a member
   (e.g. `$"Log/species={log.Species}"`), **When** the enumeration ends normally, **Then** there is
   one collection per group, each named by its key's text (e.g. `Log/species=Spruce`), and stems in
   their own group; two telemetries whose keys write the same text (e.g. `yyyy-MM` of two days
   of one month) share one cached group.
4. **Given** a format with one schema per output and no grouping set, **When** a document is
   serialized, **Then** telemetries are grouped by type; **Given** a grouping whose group accepts more
   than one type with that format, **When** its first collection would be created, **Then** it is
   refused with an exception before anything is written.
5. **Given** scenario 1, **When** the last telemetry has been serialized but the enumeration has not
   yet ended, **Then** the handler has received nothing.
6. **Given** `FromType` and a document with no telemetries of one type, **When** it is serialized,
   **Then** the set holds no collection (and no buffer exists) for that type.
7. **Given** collection limits small enough to be reached, **When** a collection becomes full after a
   telemetry, **Then** it is sealed at once, the next telemetry of its group goes to the group's next
   collection (sequence 2), no telemetry is split between two collections, and the handler receives
   both in the set only when the enumeration ends.
8. **Given** the same options used by two enumerations, one after the other, **When** both are
   serialized, **Then** each enumeration's set holds only its own collections, handed on at its own
   end.
9. **Given** a collection holding only telemetries of a class derived from another telemetry class,
   **When** it is asked whether it contains the base class, **Then** the answer is no.

---

### User Story 2 - An enumeration that does not finish deletes its collections (Priority: P1)

If the document cannot be read to its end (an exception, a cancellation, or the developer stopping
the loop early), its collections hold part of a document. They are abandoned: their buffers are
deleted, and the handler receives nothing.

**Why this priority**: A partial document sent as if it were complete misleads every query; an
unsealed Parquet file is invalid. Without this, Story 1 is unsafe.

**Independent Test**: With the memory factory and a recording handler, stop an enumeration three ways
(an exception from the document, a `break`, a cancellation) after some telemetries were serialized,
and check the handler received nothing and no buffer remains.

**Acceptance Scenarios**:

1. **Given** a document that fails part-way, **When** its telemetries are serialized until the
   failure, **Then** every collection of the document is deleted, the handler receives nothing, and
   the exception reaches the developer unchanged.
2. **Given** a loop that stops early (`break`), **When** the enumerator is disposed, **Then** the
   collections are deleted.
3. **Given** a cancellation, **When** the enumeration ends, **Then** the collections are deleted.
4. **Given** a collection already sealed because it was full, **When** the enumeration later fails,
   **Then** it is deleted with the others.
5. **Given** serializing itself throws for one telemetry inside the loop (e.g. a grouping that
   throws), **When** the enumerator is disposed, **Then** the collections are deleted.

---

### User Story 3 - The handler owns the document's collections (Priority: P2)

A client author writes a handler, with a synchronous and an asynchronous method. It receives the
document's set of collections, can read each collection's bytes as often as needed, and decides what
happens to them: keep them, or delete them once done. Without a handler of their own, collections are
kept. A slow handler slows the enumeration down instead of filling memory or disk.

**Why this priority**: It is the seam the ADX client builds on; Story 1 is useful with the default
handler alone (collections kept locally).

**Independent Test**: With the memory factory, a handler that reads each collection twice and then
deletes it, another that keeps them, and the default handler; check the buffers after each.

**Acceptance Scenarios**:

1. **Given** no handler set, **When** a document is serialized, **Then** its collections are kept.
2. **Given** a handler that reads a collection, **When** it reads it a second time, **Then** it gets
   the same bytes, and the length was known before reading (an upload can be retried).
3. **Given** a handler that deletes the collections when done, **When** it has finished, **Then** no
   buffer remains.
4. **Given** a handler that throws, **When** the document's collections are handed on, **Then** they
   are all kept, and the exception reaches the developer where the enumeration ended.
5. **Given** a handler that waits before returning, **When** the enumeration ends, **Then** it does
   not finish until the handler returns.
6. **Given** the set, **When** it is examined, **Then** it lists the document's groups and their
   collections, with totals (count, size); each collection names its group, sequence, the types it
   contains, its count in total and per type, bytes written, size, format and sealed time; each group
   its name and the types it accepts.

---

### User Story 4 - Collections on disk survive a crash (Priority: P2)

A developer chooses the file factory. If the process stops before a document's collections were
handled, no finished document is lost and no part of a document is handed on: at the next start, the
collections of each document read completely are handed to the handler again, one set per document,
and the rest are deleted.

**Why this priority**: The memory factory is enough for tests and the first example; the file factory
is what a real client runs on.

**Independent Test**: Write collections with the file factory into a test folder, leave one document
unfinished and one finished but unhandled (simulating a stop), create a new file factory over the same
folder, and check its recovery hands on the finished document's set and deletes the other.

**Acceptance Scenarios**:

1. **Given** the file factory, **When** a document is serialized, **Then** its kept collections are
   files in the factory's folder, readable after the process ends.
2. **Given** a folder with a document read completely but not yet handled, **When** a new file factory
   recovers it, **Then** the handler receives that document's set, with its groups (names, types,
   members) and collections as they were.
3. **Given** a folder with a document not read completely, **When** a new file factory recovers it,
   **Then** its collections are deleted and never handed on.
4. **Given** a folder with collections the handler kept, **When** a new file factory recovers it,
   **Then** they are left alone and not handed on again.

---

### User Story 5 - Telemetries without an enumeration (Priority: P3)

A developer serializes telemetries that did not come from a deserialize enumeration (built by hand,
from another source, in tests) with collections switched on. They begin an enumeration of their own,
attach the telemetries, and end it explicitly.

**Why this priority**: Deserialized telemetries are the main path; this keeps collections usable
everywhere else and keeps tests simple.

**Independent Test**: Serialize hand-built telemetries with collections switched on, end their
enumeration, and check the handler received the set; dispose it without ending and check the
collections were deleted.

**Acceptance Scenarios**:

1. **Given** hand-built telemetries attached to an enumeration of the developer's, **When** they are
   serialized and the enumeration completed, **Then** the handler receives their set.
2. **Given** the same, **When** the enumeration is disposed without completing, **Then** the
   collections are deleted.

---

### User Story 6 - StanForD documents into JSON Lines collections (Priority: P3)

The working example (C6): the masked StanForD Harvesting samples are deserialized and each telemetry
serialized as JSON Lines with collections on the file factory: one collection per document in read
order by default, or, with `FromType` (the shape an external-table client uses), one stems and one logs
collection per document; optionally gzipped; each line parsing back to its telemetry.

**Why this priority**: It proves the whole path on real-shaped data before the ADX client builds on
it; it needs Stories 1 to 4.

**Independent Test**: Run the samples through collections into a test folder and compare each
collection's lines with the telemetries deserialized directly.

**Acceptance Scenarios**:

1. **Given** each masked sample document, **When** it is collected as JSON Lines, **Then** its set
   holds one collection in read order (default grouping), or one Stem and one Log collection
   (`FromType`), and the line counts equal the telemetry counts.
2. **Given** JSON Lines gzip switched on, **When** a collection is sealed, **Then** it is a complete
   gzip stream whose lines equal the uncompressed run's.

---

### Edge Cases

- A telemetry larger than the collection's target size: the collection holds it alone and is sealed
  after it (collections are cut between telemetries, never inside one).
- Two concurrent enumerations on the same serialize options: each has its own collections; nothing is
  shared between them except the options.
- A telemetry serialized after its enumeration has ended (kept in a list, serialized later): refused
  with an exception naming the cause.
- A deserialize enumeration whose telemetries are never serialized: no collection is created; the
  handler receives nothing (no empty set).
- A grouping that puts a telemetry in a group that does not accept its type: refused with an exception
  at that serialize call, nothing written.
- A group name that is empty or not path-safe: refused with an exception at that serialize call.
- An enumerator held by hand and never disposed, or a process crash: nothing is handed on; the file
  factory's recovery deletes the unfinished document (Story 4); the memory factory loses it.
- The handler reads a collection after deleting it: refused.
- Collections switched off: serializing is exactly as today (spec 004), to the output the caller hands
  in.
- The synchronous path (`Deserialize` over a string, `Serialize` without `await`) with collections: the
  enumeration's end calls the handler's synchronous method; a handler that only does real work
  asynchronously documents what its synchronous method does.
- A collections overload called with options that have collections switched off: refused with an
  exception, nothing written.

## Requirements *(mandatory)*

### Functional Requirements

**Options**

- **FR-001**: The base serialize options MUST let a developer switch collections on and set: the
  collection factory, the grouping (when not set, the format's default), the handler (keeps by
  default), the collection limits (`TelemetryCollectionLimits`, spec 004's `MonitoringCollectionOptions` renamed), and whether the end of the
  source ends the document's collections (default yes; "no" is not supported in this feature and is
  refused).
- **FR-002**: With collections switched off, serializing MUST behave exactly as before this feature.
- **FR-003**: Serializing into collections MUST go through overloads that take no output (one
  telemetry or an enumerable, synchronous and asynchronous); they MUST refuse options without
  collections switched on, and the existing overloads, which take an output, MUST never collect.

**Grouping**

- **FR-004**: A grouping MUST put each telemetry in a group. A group MUST have a path-safe name, its
  identity, and the telemetry types it accepts (none listed: any); groups with equal names and types
  are the same group. A group key MUST be declarable once per telemetry type with an interpolated
  string over the telemetry's members, formatted with the invariant culture; its written text is the
  group's name, and the key returns the cached group for a text it has seen, with no allocation per
  telemetry.
- **FR-005**: The package MUST provide two groupings: `Any` (one group, any type) and `FromType` (one
  group per exact telemetry type, named after it). Other groupings plug in through the same
  abstraction; the package defines no partitions.
- **FR-006**: A format MUST provide the default grouping (JSON Lines: `Any`) and MUST be able to
  declare that it requires a single telemetry type per collection (`RequiresSingleTelemetryType`,
  because it has one schema per output, e.g. Parquet); such a format defaults to `FromType` and
  refuses a group accepting other than exactly one type before its first collection is created.
- **FR-007**: A telemetry whose exact type its group does not accept MUST be refused before it is
  written. "Accepts" and "contains" compare exact types, never base types.

**Lifetime**

- **FR-008**: A deserialize enumeration MUST give its telemetries a shared state, ended by the
  enumeration, holding named, typed values; the document's collections are kept there.
- **FR-009**: Serializing a telemetry with collections switched on MUST write it, after the
  telemetries serialized before it, into its group's open collection in its enumeration, creating the
  collection through the factory on the group's first telemetry.
- **FR-010**: After each telemetry, a collection that has reached a limit MUST be sealed at once (its
  writer freed) and kept with the document's collections; the group's next telemetry goes to its next
  collection (sequence + 1). A telemetry is never split between collections.
- **FR-011**: When the enumeration ends with its source completely read, every open collection MUST be
  sealed, and the document's set of collections handed to the handler once (no set when there are no
  collections).
- **FR-012**: When the enumeration ends otherwise (an exception, a cancellation, disposed before its
  end), every collection of the document MUST be deleted and nothing handed to the handler.
- **FR-013**: A telemetry whose enumeration has ended MUST be refused when serialized with collections
  switched on.
- **FR-014**: Telemetries without a deserialize enumeration MUST be collectable through an enumeration
  the developer begins, attaches them to, and completes or disposes (Story 5).
- **FR-015**: Collections MUST NOT seal on a timer or on their own.

**Collections and factories**

- **FR-016**: A collection MUST point to its buffer and carry its group, its sequence in the group, the
  exact types it contains, its count in total and per type, the bytes written, its size, its format, its
  state and its sealed time; it can be read again any number of times with its length known before
  reading, kept, or deleted.
- **FR-017**: A collection factory MUST create a group's collections with their buffers. The package
  MUST provide a memory factory and a file factory; other factories plug in through the same
  abstraction.
- **FR-018**: The file factory MUST, when it recovers an existing folder, hand each document read
  completely but not yet handled to the handler as one set, with its groups and collections as they
  were, delete each document not read completely, and leave kept collections alone.

**Handler**

- **FR-019**: The handler MUST receive the document's set of collections, never their contents, and
  MUST have a synchronous and an asynchronous method: the enumeration's synchronous end calls the
  synchronous one, its asynchronous end the asynchronous one. The enumeration's end MUST wait for it,
  so a slow handler slows the enumeration.
- **FR-020**: The handler MUST own the collections from the hand-over: it can keep or delete each one.
  The default handler keeps them.
- **FR-021**: A handler's exception MUST leave every collection of the set kept, and reach the
  developer where the enumeration ended.

**Formats**

- **FR-022**: A format package MUST be able to declare its own collecting settings and see a
  collection's group when the collection is created (e.g. Parquet's schema and footer later); JSON Lines
  MUST offer gzip on or off (default off) and report it in the collection's format.
- **FR-023**: A format's own estimate of bytes not yet written MUST count towards the collection's size
  limit (Parquet later buffers a row group).

**Documentation (D0)**

- **FR-024**: "Chunk" MUST be replaced by "collection" in the root README (Big data shape, Big data
  clients), the Forestry.Parquet and Forestry.StanForD.Harvesting READMEs; Parquet's *column chunk*
  and the XML reading buffer's chunks keep their names. The root README's deserialization step MUST
  no longer list "partitioning", and its "one telemetry type per file" MUST read as the grouping an
  external-table client chooses.
- **FR-025**: The package README MUST gain a how-to on collections: switching them on, groupings and
  groups, collections and factories, the enumeration's lifetime, the handler's ownership, recovery,
  and what the package does not do (send, partition, compact, span documents).

**Tests (C3, C4, A4)**

- **FR-026**: Lifetime, grouping, factories and handler behaviour MUST be tested in the package's own
  tests through the string test format and telemetries from an enumeration the test begins; the real
  enumerators' ends in the XML package's tests; JSON Lines collecting in its own tests; the StanForD
  example where XML, JSON Lines and StanForD are combined.

### Key Entities

- **Enumeration state**: Shared by all telemetries of one enumeration, ended by it (completed or not);
  holds named, typed values, among them the document's collections.
- **Grouping**: Puts each telemetry in a group; `Any` and `FromType` built in, others custom.
- **Group key**: Declared once per telemetry type with an interpolated string; writes a telemetry's
  key text into a reused buffer and returns the cached group for that text.
- **Group**: What may go in: a name (its identity, often a key's text) and the telemetry types it
  accepts.
- **Collection**: One buffer of a group: sequence, types contained, counts, bytes written, size, format,
  state (Open → Sealed → Ready → Kept or Deleted; or Open or Sealed → Deleted when the document is
  abandoned), sealed time.
- **Collection factory**: Creates collections and their buffers; memory and file built in; the file
  factory recovers after a crash.
- **TelemetryCollectionSet (the document's set)**: The collections of one enumeration, by group, with totals;
  what the handler receives.
- **Collection handler**: Receives a document's set; keeps by default.
- **Format's schema rule**: Whether a format allows several telemetry types per output (JSON Lines) or
  one schema per output (Parquet).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A developer switches collections on with one required setting (the factory) and writes
  no code to start, seal or flush a collection.
- **SC-002**: For every masked StanForD sample, collecting yields one set per document holding one
  collection in read order (default grouping) or exactly one collection per telemetry type
  (`FromType`), and 100% of telemetries are in exactly one collection.
- **SC-003**: In every test that ends an enumeration other than by reading the source completely, the
  handler receives nothing and no buffer remains.
- **SC-004**: Memory while collecting does not grow with the number of telemetries, beyond each open
  collection's own buffering (C8).
- **SC-005**: After a simulated crash, 100% of the documents read completely but not handled are
  handed on at recovery, each as one set, and none of a document not read completely.
- **SC-006**: The default test run of the package's collection tests finishes in under 10 seconds,
  without network access.

## Assumptions

- Collection names come from the group's name and the sequence (e.g. `stem.1.parquet`,
  `collection.1.jsonl`); a factory adds what keeps two documents apart. Deterministic names derived
  from the document, so a re-sent document overwrites rather than duplicates, need a document identity
  the enumeration does not have yet; later.
- Groupings by members, and turning a group's members into partitions (Hive-style paths, ADX partition
  columns), are a client's (#147).
- Uploading, the ADX client's handler, `BinaryContent` over a collection and System.ClientModel are the
  ADX client's spec.
- The existing collection writers are reused; changes to them are made only where the plan finds a
  gap.
- Nothing is released yet from this package beyond previews, so changes to its public API are
  accepted.

## Out of scope

- Sending collections anywhere (ADX client spec).
- Partitions, and groupings by members beyond a test's (#147).
- Collections spanning documents, a maximum age, compaction.
- A setting to hand full collections on before their enumeration completes.
- Document identity and replay.
- Parquet collecting (later; only FR-022's group hook and FR-023's estimate hook are in scope).
