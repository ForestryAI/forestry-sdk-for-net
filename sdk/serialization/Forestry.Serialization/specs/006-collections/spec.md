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
spec 001 (#171) replaced Core's own pipe with System.ClientModel.

## Driving needs

- **Telemetries become big data in collections** (developer, 2026-11-25): not one output per
  telemetry or per call, but collections of telemetries in the order they were serialized, by
  partition and, when the resource needs it, by telemetry type: a big data resource such as Azure
  Data Explorer reads a file as one table, so its client separates types; a format like Parquet
  always does.
- **Grouping is not storage** (developer, 2026-12-01): what happens to a collection next may never
  store it, so separating telemetry types is a collecting setting (mixed by default, call order
  kept), and a format whose design needs one schema per output (Parquet) separates them itself.
- **Intuitive to a developer** (developer, 2026-12-01): serializing keeps the handshake of
  deserializing (a format, its options, a stream or a pipe). Collections are switched on and set in
  the base serialize options; a developer enumerates telemetries and serializes each one, and never
  starts, manages or flushes a collection. An ADX client's defaults are rarely adjusted.
- **The enumeration decides the lifetime** (developer, 2026-12-01): a telemetry is an entry in a
  collection. The state shared by all telemetries of one deserialize enumeration is what serializing
  uses for collections, and the enumeration's end (the source completely read, or not) is what seals
  or abandons them. No serialize call can know it is the last; the enumeration's state does.
- **Collecting is not sending** (developer, 2026-12-01): a sealed collection must be freed and
  "something" notified. That something may upload it through a client pipeline, or do anything else;
  it is a handler, and the ADX client's handler is its own spec.

## What exists today

Found while specifying (code read 2026-12-01):

- **Serializing** (spec 004, #137): `TelemetrySerialization.Serialize`/`SerializeAsync` write one
  telemetry or an enumerable of telemetries to a `Stream` or `PipeWriter` the caller hands in, through
  the format's `TelemetryWriter` from the options (JSON Lines, spec 005, #138). The output is flushed,
  never disposed or completed.
- **Collection writers** (spec 004): `MonitoringCollectionStream` and `MonitoringCollectionPipeWriter`
  share `ICollectionWriter` (`Options`, `Sequence`, `BytesWritten`, `IsFull`); `Serialize` raises
  `Sequence` after each whole telemetry when its output is one. Completing one is its end, with a
  protected `OnCompleted(exception)` hook: ready without an exception, abandoned with one.
  `MonitoringCollectionOptions` holds `TargetSize`, `MaxTelemetries`, `SizeIsCompressed`, `LeaveOpen`
  and buffering; `SerializeOptions.DefaultCollectionOptions` holds a default. Nothing opens, seals or
  hands on a collection: that was left to "whoever collects" (#141).
- **Deserialize enumerations** (specs 002, 003): every `Deserialize`/`DeserializeAsync` overload reads
  one document. Its enumerator has two ends: `MoveNext` returning false once the source is completely
  read, and `Dispose` (always called by `foreach`, also after a `break` or an exception). Its
  `DeserializeContext` is shared by the enumeration's policies only; consumers get plain telemetries.
- **Constitution 4.0.1**: C8 says serializing "holds no state of its own" and that state across calls
  "lives in an opt-in collection writer owned by whoever collects"; the Output definition says
  "collections, partitions and storage are decided outside the package (#141)". This feature moves
  collecting into the package, so both are amended (constitution 5.0.0, see Clarifications).

## Clarifications

### Session 2026-12-01 (from the conversation on #141)

- Q: Where do collections live? → A: In Forestry.Serialization, next to the collection writers;
  Forestry.Core stays System.ClientModel only, and Forestry.Serialization takes no dependency on Core
  or System.ClientModel. The handler is the seam (developer).
- Q: Does a collection span documents? → A: No (option A): the end of the source seals, so a
  collection belongs to one document. Replay is per document. Collections spanning documents ("end
  of source seals" off) come later, with a maximum age (developer).
- Q: Is a pipeline policy, an observable or the client the owner of a collection? → A: The
  enumeration's state, shared by all telemetries of one deserialize enumeration and ended by it.
  Serializing registers each collection with it; the enumeration's end tells each collection how it
  ended (developer).
- Q: Does a collection seal itself after a quiet interval? → A: No. The enumeration's end is explicit;
  a timer would race with writing and could seal half a document (developer).
- Q: What happens at the seal? → A: The writer and its buffers are freed, and a small handle goes to
  a handler in the options, which owns the stored bytes from then on (developer).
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
  reused (written, then emptied to start again), so each collection needs its own output from the
  store (developer).

### Session 2026-12-01 (/speckit-clarify)

- Q: When a collection is sealed early because it is full and the same document later fails, is it
  still handed on? → A: No (option A): a full collection is sealed at once (its writer freed) but
  handed to the handler only when the enumeration completes; if the enumeration fails, all of the
  document's collections are deleted. A document's collections are handed on all together or not at
  all. A setting to hand full collections on at once may come later (developer's gut feeling).
- Q: Why are Stem and Log telemetries in two collections when a collection keeps serialize order? →
  A: They need not be. Grouping is not storage: whether telemetry types are separated is a collecting
  setting, not set by default, so the format decides: JSON Lines mixes them in call order, a format
  with one schema per output (Parquet) separates them, and explicitly mixing with such a format is
  refused. An ADX external-table client separates them, since a file is one table (developer,
  review of the acceptance scenarios).

## User Scenarios & Testing *(mandatory)*

The users of this feature are:

- a **developer** who deserializes documents and serializes each telemetry with collections switched
  on, expecting a document's telemetries collected in order (by partition, and by type when asked)
  without managing them
- a **client author** (the ADX client next) who writes a handler that takes sealed collections and
  sends them, and needs to know when a collection is final, what it holds, and when its bytes can go
- an **operator** of a client that crashed, who expects nothing sealed to be lost and nothing
  half-written to be sent
- a **reader** of the documentation who needs to know what a collection is, when it ends, and what
  the package does not do (send, partition by itself, compact)

Serializing is still tested in the package's own tests through the string test format (C3); the JSON
Lines package tests its own collecting, and the StanForD samples make the working example (C6).

### User Story 1 - A document's telemetries become sealed collections (Priority: P1)

A developer switches collections on in the serialize options with a store and a handler, then
enumerates a document's telemetries and serializes each one. By default a document's telemetries go
into one collection (per partition) in the order they were serialized; when the settings or the format
separate telemetry types, each type gets its own collection, opened on its first telemetry. When the
document has been read completely, every collection of that document is sealed and the handler hears
about each one, once.

**Why this priority**: It is the feature: telemetries become big data ready files without the
developer managing them.

**Independent Test**: With the memory store and a recording handler, deserialize a small document
with two telemetry types, serialize each telemetry, and check that the handler received, after the
enumeration ended and not before, one collection in call order; then with types separated, one per
type.

**Acceptance Scenarios**:

1. **Given** collections switched on (types not separated) and a document whose telemetries are
   serialized in the order stem 1, log 1, log 2, stem 2, log 3, **When** the enumeration ends
   normally, **Then** the handler receives one sealed collection holding them in that order, with
   its telemetry count, size and the telemetry types it holds.
2. **Given** the same with telemetry types separated, **When** the enumeration ends normally,
   **Then** the handler receives two sealed collections: Stem (stem 1, stem 2) and Log (log 1, log 2,
   log 3), each in call order with its count and size.
3. **Given** a format that allows one schema per output, **When** the settings do not say whether
   types are separated, **Then** the format separates them; **When** the settings explicitly mix
   them, **Then** the options are refused when they lock.
4. **Given** scenario 1, **When** the last telemetry has been serialized but the enumeration has not
   yet ended, **Then** no collection is sealed yet.
5. **Given** types separated and a document with no telemetries of one type, **When** it is
   serialized, **Then** no collection (and no stored bytes) exists for that type.
6. **Given** collection limits small enough to be reached, **When** a collection becomes full after a
   telemetry, **Then** it is sealed at once, the next telemetry of its group (partition, and type
   when separated) opens a new one, no
   telemetry is split between two collections, and the handler hears of both only when the
   enumeration ends.
7. **Given** a partition function in the options, **When** telemetries have two partition keys,
   **Then** there is one collection per partition key (and type, when separated), each sealed when
   the enumeration ends.
8. **Given** the same options used by two enumerations, one after the other, **When** both are
   serialized, **Then** each enumeration's collections are its own, and each is sealed when its own
   enumeration ends.

---

### User Story 2 - An enumeration that does not finish abandons its collections (Priority: P1)

If the document cannot be read to its end (an exception, a cancellation, or the developer stopping
the loop early), its collections hold part of a document. They are abandoned: their bytes are deleted
from the store, and the handler hears nothing about them.

**Why this priority**: A partial document sent as if it were complete misleads every query; an
unsealed Parquet file is invalid. Without this, Story 1 is unsafe.

**Independent Test**: With the memory store and a recording handler, stop an enumeration three ways
(an exception from the document, a `break`, a cancellation) after some telemetries were serialized,
and check the handler received nothing and the store is empty.

**Acceptance Scenarios**:

1. **Given** a document that fails part-way, **When** its telemetries are serialized until the
   failure, **Then** every open collection is abandoned, the store holds nothing of them, and the
   exception reaches the developer unchanged.
2. **Given** a loop that stops early (`break`), **When** the enumerator is disposed, **Then** the
   collections are abandoned.
3. **Given** a cancellation, **When** the enumeration ends, **Then** the collections are abandoned.
4. **Given** a collection already sealed early on its limits, **When** the enumeration later fails,
   **Then** it is deleted with the open ones, and the handler hears of none of the document's
   collections.
5. **Given** serializing itself throws for one telemetry inside the loop, **When** the enumerator is
   disposed, **Then** the collections are abandoned.

---

### User Story 3 - The handler owns sealed collections (Priority: P2)

A client author writes a handler, with a synchronous and an asynchronous method. It receives a small handle per sealed collection (not the
collection itself), can read the collection's bytes again as often as needed, and decides what
happens to them: keep them, or delete them once done. Without a handler of their own, collections are
kept. A slow handler slows the enumeration down instead of filling memory or disk.

**Why this priority**: It is the seam the ADX client builds on; Story 1 is useful with the default
handler alone (collections kept locally).

**Independent Test**: With the memory store, a handler that reads each collection twice and then
deletes it, another that keeps it, and the default handler; check the stored bytes after each.

**Acceptance Scenarios**:

1. **Given** no handler set, **When** a document is serialized, **Then** its sealed collections stay
   in the store.
2. **Given** a handler that reads a sealed collection, **When** it reads it a second time, **Then** it
   gets the same bytes and length (an upload can be retried).
3. **Given** a handler that deletes a collection when done, **When** it has finished, **Then** the
   store no longer holds it.
4. **Given** a handler that throws, **When** a collection is sealed, **Then** the collection stays in
   the store and the exception reaches the developer where the seal ran (the enumeration's end).
5. **Given** a handler that waits before returning, **When** a collection is sealed, **Then** the
   enumeration does not move on until the handler returns.
6. **Given** a sealed collection's handle, **When** it is examined, **Then** it names the telemetry
   type, partition key, format, telemetry count, size, sealed time and where the store keeps it.

---

### User Story 4 - Collections on disk survive a crash (Priority: P2)

A developer chooses the file store. If the process stops while collections are open or sealed but not
yet handled, nothing ready is lost and no part of a document is handed on: at the next start, ready
collections (their document completely read) are handed to the handler again, and the rest are
deleted.

**Why this priority**: The memory store is enough for tests and the first example; the file store is
what a real client runs on.

**Independent Test**: Write collections with the file store into a test folder, leave one open and one
sealed but unhandled (simulating a stop), create a new store over the same folder, and check its
startup pass hands on the sealed one and deletes the open one.

**Acceptance Scenarios**:

1. **Given** the file store, **When** a document is serialized, **Then** its sealed collections are
   files in the store's folder, readable after the process ends.
2. **Given** a folder with a ready (its enumeration completed), unhandled collection, **When** a new
   file store starts over it, **Then** the handler receives that collection.
3. **Given** a folder with an unsealed collection, or one sealed early whose enumeration had not
   completed, **When** a new file store starts over it, **Then**
   it is deleted and never handed on.
4. **Given** a folder with a collection the handler kept, **When** a new file store starts over it,
   **Then** it is left alone and not handed on again.

---

### User Story 5 - Telemetries without an enumeration (Priority: P3)

A developer serializes telemetries that did not come from a deserialize enumeration (built by hand,
from another source, in tests) with collections switched on. They get collections too, and end them
explicitly.

**Why this priority**: Deserialized telemetries are the main path; this keeps collections usable
everywhere else and keeps tests simple.

**Independent Test**: Serialize hand-built telemetries with collections switched on, end them
explicitly, and check the handler received the sealed collections; end them with an exception and
check they were abandoned.

**Acceptance Scenarios**:

1. **Given** hand-built telemetries and collections switched on, **When** they are serialized and
   ended explicitly, **Then** their collections are sealed and handed on.
2. **Given** the same, **When** they are ended with an exception, or never ended and disposed,
   **Then** their collections are abandoned.

---

### User Story 6 - StanForD documents into JSON Lines collections (Priority: P3)

The working example (C6): the masked StanForD Harvesting samples are deserialized and each telemetry
serialized as JSON Lines with collections on the file store, giving one file per document in read
order, or, with types separated (the shape an external-table client uses), one stems file and one logs
file per document, optionally gzipped, each line parsing back to its telemetry.

**Why this priority**: It proves the whole path on real-shaped data before the ADX client builds on
it; it needs Stories 1 to 4.

**Independent Test**: Run the samples through collections into a test folder and compare each
collection's lines with the telemetries deserialized directly.

**Acceptance Scenarios**:

1. **Given** each masked sample document, **When** it is collected as JSON Lines, **Then** there is
   one sealed collection per document in read order (types mixed), or one Stem and one Log
   collection per document (types separated), and their line counts equal
   the telemetry counts.
2. **Given** JSON Lines gzip switched on, **When** a collection is sealed, **Then** it is a complete
   gzip stream whose lines equal the uncompressed run's.

---

### Edge Cases

- A telemetry larger than the collection's target size: the collection holds it alone and is sealed
  after it (collections are cut between telemetries, never inside one).
- Two concurrent enumerations on the same serialize options: each has its own collections; nothing is
  shared between them except the options.
- A telemetry serialized after its enumeration has ended (kept in a list, serialized later): refused
  with an exception naming the cause, since its enumeration's collections are already sealed.
- A deserialize enumeration whose telemetries are never serialized: nothing is opened, nothing sealed.
- An enumerator held by hand and never disposed, or a process crash: no seal happens; the file store's
  startup pass deletes the open collections (Story 4), the memory store loses them.
- The handler reads a collection after deleting it: refused by the store.
- Collections switched off: serializing is exactly as today (spec 004), to the output the caller hands
  in.
- A partition function that throws for a telemetry: the exception reaches the developer at that
  serialize call; the enumeration's collections are abandoned when its enumerator is disposed.
- The synchronous path (`Deserialize` over a string, `Serialize` without `await`) with collections:
  seals call the handler's synchronous method; a handler that only does real work asynchronously
  documents what its synchronous method does.
- A collections overload called with options that have collections switched off: refused with an
  exception, nothing written.

## Requirements *(mandatory)*

### Functional Requirements

**Options**

- **FR-001**: The base serialize options MUST let a developer switch collections on and set: the
  collection store, the collection handler, the partition function, whether telemetry types are
  separated (not set by default: the format decides; JSON Lines mixes), the collection limits (today's
  `MonitoringCollectionOptions`), and whether the end of the source seals (default yes; "no" is not
  supported in this feature and is refused).
- **FR-001a**: A format MUST be able to declare that it allows one schema per output; it then
  separates telemetry types when the settings do not say, and options that explicitly mix types are
  refused when they lock.
- **FR-002**: With collections switched off, serializing MUST behave exactly as before this feature.
- **FR-002a**: Serializing into collections MUST go through overloads that take no output (one
  telemetry or an enumerable, synchronous and asynchronous); they MUST refuse options without
  collections switched on, and the existing overloads, which take an output, MUST never collect.

**Lifetime**

- **FR-003**: A deserialize enumeration MUST give its telemetries a shared state, ended by the
  enumeration, that serializing can use; how it is reached from a telemetry is decided in the plan.
- **FR-004**: Serializing a telemetry with collections switched on MUST write it into the open
  collection for its partition key (and its telemetry type, when types are separated) within its
  enumeration, after the telemetries serialized before it, opening that collection on its first
  telemetry and registering it with the enumeration's state.
- **FR-005**: When the enumeration ends with its source completely read, every open collection of
  that enumeration MUST be sealed, and every collection of that enumeration (sealed early or at its
  end) handed to the handler, once each.
- **FR-006**: When the enumeration ends otherwise (an exception, a cancellation, disposed before its
  end), every collection of that enumeration, open or sealed early, MUST be abandoned: deleted from
  the store and never handed to the handler.
- **FR-007**: After each telemetry, a collection that has reached a limit MUST be sealed at once (its
  writer freed) and held until the enumeration ends (FR-005, FR-006); the next telemetry of its group
  (partition, and type when separated) opens a new collection. A telemetry is never split between collections.
- **FR-008**: A telemetry whose enumeration has ended MUST be refused when serialized with collections
  switched on.
- **FR-009**: Telemetries without an enumeration MUST be collectable through an explicitly ended
  scope, sealed when ended normally and abandoned otherwise (Story 5).
- **FR-010**: Collections MUST NOT seal on a timer or on their own.

**Store**

- **FR-011**: A collection store MUST open a collection for writing, open a sealed collection for
  reading any number of times with its length known before reading, and delete a collection.
- **FR-012**: The package MUST provide a memory store and a file store; other stores plug in through
  the same abstraction.
- **FR-013**: The file store MUST, when it starts over an existing folder, hand ready and unhandled
  collections to the handler and delete unsealed ones and sealed ones whose enumeration had not
  completed, leaving kept collections alone.

**Handler**

- **FR-014**: At the seal, the collection's writer and buffers MUST be released, and a handle (store
  key, format, telemetry type, partition key, size, telemetry count, sealed time) handed to the
  handler; never the collection's contents.
- **FR-015**: The handler MUST have a synchronous and an asynchronous method; a seal on the synchronous
  path (a synchronous enumeration or serialize call) calls the synchronous one, on the asynchronous
  path the asynchronous one. The seal MUST wait for it, so a slow handler slows the enumeration.
- **FR-016**: The handler MUST own the stored bytes from the hand-over: it can keep them or delete them.
  The default handler keeps them.
- **FR-017**: A handler's exception MUST leave the collection kept, and reach the developer where the
  seal ran.

**Formats**

- **FR-018**: A format package MUST be able to declare its own collecting settings; JSON Lines MUST
  offer gzip on or off (default off) and report it in the handle's format.
- **FR-019**: A format's own estimate of bytes not yet written MUST count towards the collection's size
  limit (Parquet later buffers a row group).

**Documentation (D0)**

- **FR-020**: "Chunk" MUST be replaced by "collection" in the root README (Big data shape, Big data
  clients), the Forestry.Parquet and Forestry.StanForD.Harvesting READMEs; Parquet's *column chunk*
  and the XML reading buffer's chunks keep their names. The root README's deserialization step MUST
  no longer list "partitioning".
- **FR-021**: The package README MUST gain a how-to page on collections: switching them on, the
  lifetime from the enumeration, the handler's ownership, the stores, and what the package does not
  do (send, define partitions, compact, span documents).

**Tests (C3, C4, A4)**

- **FR-022**: Lifetime, store and handler behaviour MUST be tested in the package's own tests through
  the string test format and telemetries from a test enumeration; JSON Lines collecting in its own
  tests; the StanForD example where XML, JSON Lines and StanForD are combined.

### Key Entities

- **Collection**: Telemetries of one partition key from one enumeration, in serialize order, and of
  one type when types are separated, written into one stored output; states Open → Sealed → Ready (its enumeration completed) → Handled (kept or
  deleted), or Open or Sealed → Abandoned.
- **Enumeration state**: Shared by all telemetries of one deserialize enumeration, ended by it
  (completed or not); holds the enumeration's open collections.
- **Collection store**: Where collections' bytes live: opened for writing, read again, deleted; memory
  or file.
- **Sealed collection (handle)**: What the handler receives: store key, format, the telemetry types
  it holds, partition key, size, telemetry count, sealed time; owns the stored bytes.
- **Collection handler**: What is told about each sealed collection; keeps by default.
- **Partition function**: Gives a telemetry's partition key; without one, there is one partition.
- **Format's schema rule**: Whether a format allows several telemetry types per output (JSON Lines) or
  one schema per output (Parquet).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A developer switches collections on with three settings at most (store, handler, and
  optionally the partition function) and writes no code to start, seal or flush a collection.
- **SC-002**: For every masked StanForD sample, collecting yields exactly one collection per document
  in read order (types mixed), or exactly one per telemetry type per document (types separated), and
  100% of telemetries are in exactly one collection.
- **SC-003**: In every test that ends an enumeration other than by reading the source completely, the
  handler receives nothing and the store is left empty.
- **SC-004**: Memory while collecting does not grow with the number of telemetries, beyond each open
  collection's own buffering (C8).
- **SC-005**: After a simulated crash, 100% of ready and unhandled collections are handed on at the
  next start, and none of a document not completely read.
- **SC-006**: The default test run of the package's collection tests finishes in under 10 seconds,
  without network access.

## Assumptions

- Store keys are unique per collection (e.g. telemetry type when separated, partition key and a
  unique part).
  Deterministic names derived from the document, so a re-sent document overwrites rather than
  duplicates, need a document identity the enumeration does not have yet; later.
- The file store's folder layout follows the partition path once #147 defines one; until then, one
  folder per telemetry type when types are separated, none when mixed.
- Partition metadata (which members, formatting, Hive-style paths) is #147; this feature only calls a
  partition function from the options.
- Uploading, the ADX client's handler, `BinaryContent` over a store and System.ClientModel are the ADX
  client's spec.
- The existing collection writers are reused; changes to them are made only where the plan finds a
  gap.
- Nothing is released yet from this package beyond previews, so changes to its public API are
  accepted.

## Out of scope

- Sending collections anywhere (ADX client spec).
- Partition metadata (#147).
- Collections spanning documents, a maximum age, compaction.
- A setting to hand full collections on before their enumeration completes.
- Document identity and replay.
- Parquet collecting (later; only FR-019's estimate hook is in scope).
