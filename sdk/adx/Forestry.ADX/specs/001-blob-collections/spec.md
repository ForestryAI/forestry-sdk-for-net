# Feature Specification: Collections of telemetries to Blob Storage for ADX

**Feature Branch**: `adx-setup`

**Created**: 2026-12-02

**Status**: Draft (clarified 2026-12-02)

**Input**: User description: "The ADX client: the first client using observers to create partitioned collections that can be ingested. Shaped like `new AzureDataExplorerClient(options, new DefaultAzureCredential())`, with a Blob Storage URL. The client only interacts with Azure Blob Storage; ADX acts on the blobs as external storage (developer, 2026-12-02, to confirm later). Later the same day: \"Very simple: `var client = new AzureDataExplorerClient(...); ClientResult<Ingestion> response = await client.IngestAsync(?)` where ? is from a file, directory of files, stream, etc. and the result explains what was ingested. Options can be set but we might have custom setups like AddHarvesting(), AddForwarding(), AddQuality() that have preset partitions, block sizes, etc. So what the user has to do should be super simple.\" Then: presets in a bridging package; `UploadHarvestingAsync` in the bridge so there is no confusion about which files are picked up or which telemetries are created; upload rather than ingest. Then: \"if multiple files are needed the user builds that enumeration logic, leaving UploadHarvestingAsync([file, stream, pipereader]) to only work on individual files, streams and pipereaders, i.e. a single document.\" Then: \"Uploading even from a file is just a stream. Let's ignore the file name totally. That is the user's problem. Maybe an option later on to check file extensions but at the moment treat it like any other stream.\""

## Driving needs

- **Telemetries reach ADX** (developer, 2026-12-02): documents deserialized into telemetries end up as
  blobs in Azure Blob Storage that ADX reads in place as external tables. The client talks to Blob
  Storage only (constitution C1).
- **The first client to observe a deserialization** (developer, 2026-12-02): the client gathers
  telemetries into collections, one telemetry type and one partition each, through Forestry.Serialization's
  observer factories (spec 006, #141); partition folders and file names are the client's (#147).
- **Shaped like an Azure SDK client** (developer, 2026-12-02): one client, created from a Blob Storage
  location, a credential such as `DefaultAzureCredential`, and options.
- **Super simple to use** (developer, 2026-12-02): create the client and upload; the result explains what
  was uploaded. Presets for each kind of StanForD document (partitions, block sizes, telemetries) come
  from a bridge package, so the user sets nothing by hand unless they want to.
- **Block blobs** (developer, 2026-12-02): collections are streamed as blocks and committed by the client;
  until then ADX cannot see them. Other block blob characteristics matter later.
- **Resent, partial and concatenated documents** (developer, 2026-12-02): machines resend documents, and
  users sometimes load partial or concatenated documents. Names carrying the source and the range of
  telemetries let the client check before committing.

## What exists today

Found while specifying (code read 2026-12-02):

- **Forestry.ADX**: source and test projects, no public types (set up in `3786291`).
- **Observing a deserialization** (Forestry.Serialization spec 006): `DeserializeOptions.AsyncObservers`
  holds factories called once per deserialization; each observer hears every telemetry, then exactly one
  end: completed, or an error saying why (failure, cancellation, an early stop).
- **Bounded writers** (Forestry.Serialization): `BoundedTelemetryStream` and `BoundedTelemetryPipeWriter`
  count telemetries and bytes, say when they reach their target size, and report the output ready or
  abandoned when completed. JSON Lines is the only writing format today (Forestry.Serialization.JsonLines).
- **A collecting observer** exists as a test fixture in Forestry.StanForD (`CollectingObserver`): one JSON
  Lines collection per telemetry type, in memory, sealed on completion and abandoned on error. It has no
  partitions and no storage.
- **The pipeline** (Forestry.Core 1.0.0-rc.1): System.ClientModel's pipeline with Forestry's retry policy
  and `User-Agent`. System.ClientModel 1.17.0 has `AuthenticationTokenProvider` and a bearer token
  policy; Azure.Core's `TokenCredential` (so `DefaultAzureCredential`) is accepted where an
  `AuthenticationTokenProvider` is expected (Azure.Core 1.48.0 and later).
- **Telemetries carry no partition**: `Telemetry` exposes only its typed members; which of them date a
  telemetry, place it in a partition (e.g. a contract number) or identify its source and sequence (e.g. a
  machine and a stem key) is not known to Forestry.Serialization.
- **StanForD repeats a stem**: each Harvesting document repeats the previous document's last stem, so
  ranges of consecutive documents from one machine overlap by one stem as a rule.

## Clarifications

### Session 2026-12-02

- Q: When are collections sent: staged in a local file, streamed to Blob Storage in blocks, or buffered in
  memory? → A: Streamed as blocks while they are written; this matters later for other block blob
  characteristics.
- Q: Must a document's collections be all or nothing? → A: The client commits the blocks; until then ADX
  cannot see the blob. If the deserialization fails, or anything else goes wrong, nothing is committed, so
  ADX cannot read what was transferred. The client either retries, or leaves the uncommitted blocks, which
  Azure removes after 7 days.
- Q: Which partition folder form? → A: `key=value` for every partition section. Telemetries are historical,
  so the date goes first, `year={year}/month={month}/day={day}`, then the contract, `contract={contract}`.
  Depending on the telemetry type the date may be shortened to year and month only.
- Q: What does the client do when a collection's range overlaps committed blobs from the same source and
  type in its partition, and does the check belong in this spec? → A: In this spec. Skip the commit when
  nothing new would be added, otherwise commit; report either way. A resent document (same range) and a
  partial one (inside a committed range) are skipped and reported; a concatenated one (covering committed
  ranges) is committed and the overlap reported, pre-washing combing out the duplicates; a range whose
  first value is only the previous range's last (StanForD repeats the last stem) is no overlap.
- Q: Where do presets such as `AddHarvesting()` live? → A: In a bridge package, `Forestry.ADX.StanForD`
  (constitution 1.1.0), since Forestry.ADX knows no standard.
- Q: Does the client pick a preset by file extension? → A: No: the bridge has an upload method per kind of
  document, e.g. `UploadHarvestingAsync`, so there is no confusion about which files are picked up or which
  telemetries are created.
- Q: Does an upload take several documents (a directory)? → A: No: one document per call. A caller with
  several files enumerates them and uploads each.
- Q: Does an upload take a file path? → A: No: a file is just a stream. The client takes a `Stream` or a
  `PipeReader` and ignores file names entirely; which file holds which kind of document is the caller's
  concern. An option to check file extensions may come later.
- Q: Ingest or upload? → A: Upload (`UploadAsync`, `UploadHarvestingAsync`): in ADX, ingestion means
  copying into its tables, which the client does not do.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Create the client and upload a document (Priority: P1)

A client developer creates an `AzureDataExplorerClient` from a Blob Storage container's URL, a credential
(e.g. `DefaultAzureCredential`) and options. They upload one document, from a `Stream` or a `PipeReader`,
with a document kind: the deserialize options and the telemetry type layouts for that kind of document. The
client deserializes the document, streams one collection per telemetry type as JSON Lines in blocks,
commits each collection as a blob once the whole document has been read, and returns
`ClientResult<Upload>` explaining what was uploaded.

**Why this priority**: It is the whole path end to end, from a document to blobs ADX can read; every other
story refines it.

**Independent Test**: With a mock transport answering Blob Storage's calls, upload a test document of the
test project's own telemetry types and check that blocks were put for each telemetry type, and that each type's block list was
committed only after the document was read completely, with a bearer token on every request.

**Acceptance Scenarios**:

1. **Given** a client created from a container URL, a credential and options, **When** a document is
   uploaded, **Then** every telemetry of the document is in exactly one committed blob, each blob holds
   telemetries of one type only, and the result lists each blob.
2. **Given** the same document as a `Stream` and as a `PipeReader`, **When** each is uploaded to its own
   container, **Then** both give the same blobs.
3. **Given** a document being uploaded, **When** its telemetries are written, **Then** they are put as blocks
   while the document is read, and no block list is committed before the document has been read
   completely.
4. **Given** a credential, **When** the client calls Blob Storage, **Then** every request carries a token for
   Azure Storage from that credential.
5. **Given** options with no retry policy, **When** Blob Storage answers 503 then success, **Then** the call
   is retried with Forestry.Core's retry policy and each block and block list is accepted once.
6. **Given** a document that fails to deserialize part way, **When** it is uploaded, **Then** no block list of
   that document is committed, the blocks already put are left to expire, and the caller gets the
   deserialization's exception.
7. **Given** a call that is cancelled or stopped early, **When** it ends, **Then** no block list of that
   document is committed, and the caller gets an `OperationCanceledException`.
8. **Given** the client's exceptions, diagnostics and anything else it writes, **When** they are searched
   for the token and any SAS signature, **Then** neither appears (S0).

---

### User Story 2 - Partitions and a layout ADX can declare (Priority: P1)

The client developer says, per telemetry type, its folder name, the member that dates it and to which
depth (year, month and day; or year and month), and the members that partition it after the date (e.g.
the contract number). A document spanning several days or contracts gives one collection per type and
partition. The README shows the layout as an ADX external table declares it.

**Why this priority**: External tables are defined over the layout, and ADX prunes partitions by it;
telemetries are historical, so most queries select by date first.

**Independent Test**: Upload a test document holding stems of two days and two contracts and check the
blob names: one blob per type, day and contract, each under
`{type}/year=…/month=…/day=…/contract=…/`, as the README's layout section describes.

**Acceptance Scenarios**:

1. **Given** Stem dated to the day and partitioned by contract, **When** a document with stems of two
   contracts on one day is uploaded, **Then** there are two Stem blobs under
   `stem/year=2026/month=12/day=02/contract={contract}/`, one per contract, and no stem is in the wrong one.
2. **Given** a telemetry type dated to the month only, **When** a document is uploaded, **Then** its blobs are
   under `year=…/month=…/` with no `day=` section, and the other partitions follow.
3. **Given** a telemetry type with no date or partition members set, **When** a document is uploaded, **Then**
   its telemetries go to one collection under the type's folder, with no partition sections.
4. **Given** a partition value that cannot be part of a blob name as it is (e.g. `/`, `?`, `=`), **When** it
   is written, **Then** it is escaped as the README says, and two different values never give the same
   section.
5. **Given** a date or partition member with no value (null) on a telemetry, **When** it is written, **Then**
   it goes to the section the README names for a missing value, not to another partition.
6. **Given** the README's layout section, **When** a reader writes an external table's partitions and path
   format from it, **Then** the table reads every blob the client committed for that type.

---

### User Story 3 - Large documents with bounded memory (Priority: P2)

The client developer sets a target size for collections and a block size. Telemetries leave memory as
blocks as they are written; a collection reaching its target size is closed and a new one started in the
same partition, and both are committed when the document completes. Large documents and slow networks
never make the client hold more than the options bound.

**Why this priority**: Production documents are large and many are uploaded; the first stories work without it
on small documents, but not in production.

**Independent Test**: With a small target size and block size, upload a document whose collections pass
them, and check that each type and partition has several blobs, none much above the target, each of
several blocks, all the telemetries are there once, and memory stayed within the bound measured by a
performance test.

**Acceptance Scenarios**:

1. **Given** a block size, **When** a collection's written telemetries reach it, **Then** a block is put and
   its memory is released.
2. **Given** a target size, **When** a collection reaches it after a whole telemetry, **Then** the collection
   is closed and the next telemetry of that type and partition starts a new one; both are committed only
   when the document completes.
3. **Given** a document that fails after one of its collections was closed on size, **When** it is uploaded,
   **Then** neither that collection nor any other of the document is committed.
4. **Given** inputs ten times larger, **When** they are uploaded, **Then** the client's peak memory does not grow
   with them (C3; trait `Category=Performance`).

---

### User Story 4 - Resent, partial and concatenated documents (Priority: P2)

A machine resends a document, or a user loads a partial or a concatenated document. Each blob's name
carries its source, its telemetry type and the range of its telemetries' sequence (e.g.
`{machine}-stem-{first stem key}-{last stem key}`), so before committing, the client checks the partition
for blobs from the same source whose ranges overlap.

**Why this priority**: Resent documents are common in production; catching them before commit keeps
duplicates out of ADX, but the first stories already work without it.

**Independent Test**: Upload a document, then the same document again, then a document cut from its
first half, then one made of two documents concatenated, and check that the first is committed, the
second and third are skipped and reported, and the fourth is committed with its overlap reported.

**Acceptance Scenarios**:

1. **Given** a telemetry type with a source member and a sequence member set, **When** a collection is
   committed, **Then** its blob's name carries the source, the type and the first and last sequence values
   it holds.
2. **Given** a document already committed, **When** the same document is uploaded again, **Then** the client
   finds a blob with the same source and range before committing, skips the commit, and reports the
   collection as resent.
3. **Given** a partial document, whose range lies inside a committed blob's range from the same source,
   **When** it is uploaded, **Then** the client skips the commit and reports the collection as already
   committed.
4. **Given** a concatenated document, whose range covers committed blobs' ranges from the same source,
   **When** it is uploaded, **Then** the client commits it and reports the blobs it overlaps.
5. **Given** two consecutive Harvesting documents from one machine, **When** they are uploaded, **Then** the
   one stem the second repeats (its first value equal to the previous range's last) is not an overlap, and
   both are committed with nothing reported.

---

### User Story 5 - Harvesting in one call (Priority: P1)

A developer adds Forestry.ADX.StanForD, creates the client, and uploads Harvesting documents in one call,
`UploadHarvestingAsync`, from a `Stream` or a `PipeReader`. The Harvesting preset sets everything: StanForD
Harvesting's deserialize options; the Stem and Log telemetries; their folders, dates (day), partitions
(contract), sources (machine) and sequences (stem key); and block and target sizes. `AddHarvesting()` on
the client options adjusts the preset when the defaults do not fit. Forwarding and Quality follow the same
way once Forestry.StanForD reads them.

**Why this priority**: It is what the user does; without it every user writes the layouts by hand.

**Independent Test**: With a mock transport, upload a masked Harvesting document with
`UploadHarvestingAsync` and nothing else set, and check the Stem and Log blobs, their names and the result.

**Acceptance Scenarios**:

1. **Given** a client with default options, **When** `UploadHarvestingAsync` uploads a masked Harvesting
   document from a `Stream`, **Then** Stem and Log blobs are committed under
   `{stem|log}/year=…/month=…/day=…/contract=…/{machine}-{type}-{first}-{last}…`, and the result lists them.
2. **Given** the same Harvesting document as a `PipeReader`, **When** `UploadHarvestingAsync` uploads it,
   **Then** the blobs are the same as from the `Stream`.
3. **Given** `AddHarvesting()` with an adjusted target size or partition, **When** Harvesting is uploaded,
   **Then** the adjustment is used and the rest of the preset kept.
4. **Given** the bridge, **When** its references are listed, **Then** they are Forestry.ADX and
   Forestry.StanForD only (A1).

---

### User Story 6 - The README and the samples show the way (Priority: P3)

A developer opens Forestry.ADX's README and learns how to create the client, how blocks, partitions and the
layout work, how to declare the matching external table in ADX, what happens when a document fails or is
resent, and the options. Every example is a test (D0).

**Why this priority**: The README is how the client is judged and how the external tables get declared;
it has no value before Stories 1 and 2.

**Independent Test**: Read the README against the code; run the README tests.

**Acceptance Scenarios**:

1. **Given** the README, **When** a reader looks for how to start, **Then** the first example creates the
   client with `DefaultAzureCredential` and uploads Harvesting documents with `UploadHarvestingAsync`.
2. **Given** the README, **When** a reader declares an external table, **Then** the layout section gives its
   path format and partitions per telemetry type, and the data format (JSON Lines, and the compression).
3. **Given** the README, **When** a reader looks for failures, **Then** it says nothing of a failed,
   cancelled or stopped document is committed, and that its blocks expire after 7 days.
4. **Given** every example in the README, **When** the tests run, **Then** each runs as a test and passes.

---

### Edge Cases

- A document with no telemetries puts no block and commits no blob.
- A telemetry type in the document with no folder name set uses the type's name, as the README states.
- The credential fails to give a token: the call fails before any block is put, and the exception says the
  credential failed without carrying its secrets.
- Blob Storage refuses a call that retrying cannot fix (403, a missing container): the document fails with
  System.ClientModel's `ClientResultException`; nothing of it is committed.
- Committing a document's blobs fails part way (one block list is committed, the next fails after its
  retries): the caller learns which blobs were committed and which were not; the uncommitted blocks
  expire.
- The same document uploaded twice at the same time: both write blocks under the same name; at most one commit
  wins, and the other is skipped and reported as resent.
- A collection whose telemetries have no sequence value: its name uses the form the README names for a
  missing range, and it is never matched as a resend.
- The container URL already carries a SAS: out of scope for this spec (credential only); the README says
  so.
- An observer the caller added to the same deserialize options also runs; the client's observer does not
  depend on it.

## Requirements *(mandatory)*

### Functional Requirements

**The client (C0, C1, S0)**

- **FR-001**: Forestry.ADX MUST offer `AzureDataExplorerClient`, created from a Blob Storage container's
  URL, an `AuthenticationTokenProvider`, and optional `AzureDataExplorerClientOptions` deriving from
  System.ClientModel's `ClientPipelineOptions`.
- **FR-002**: The client MUST call Blob Storage through a pipeline created with Forestry.Core's defaults from the
  caller's options, adding a bearer token policy for Azure Storage's scope. The caller's options MUST NOT
  be changed.
- **FR-003**: The client MUST call Azure Blob Storage only, through its REST API, and reference no Azure.Core,
  Azure.Storage.Blobs, Azure.Identity or Kusto package (C1, A1).
- **FR-004**: The client MUST upload one document per call, asynchronously, with a cancellation token,
  from a `Stream` or a `PipeReader`, with a document kind (deserialize options, telemetry
  type layouts, sizes), observing the deserialization with an observer of its own added through
  `AsyncObservers`, and return `ClientResult<Upload>`. It MUST NOT take file paths, enumerate files or
  look at file names.
- **FR-005**: Nothing the client writes (exceptions, diagnostics) MUST contain a token, an `Authorization`
  value or a SAS signature (S0).

**Collections as block blobs (C0, C3)**

- **FR-006**: Each collection MUST hold telemetries of one type and one partition, written as JSON Lines
  through Forestry.Serialization's bounded writers, and streamed to Blob Storage as blocks of a block blob
  while it is written.
- **FR-007**: A block MUST be put when the collection's unsent bytes reach the block size, and at the
  collection's close; the block size MUST have a default and be settable in the options.
- **FR-008**: A collection MUST be closed at its target size (after a whole telemetry) or when its document
  has been read completely; the target size MUST have a default and be settable in the options.
- **FR-009**: The client MUST commit a document's collections (their block lists) only after the document
  has been read completely; when it does not complete (failure, cancellation, an early stop, an observer's
  exception) nothing of it MUST be committed, and the blocks put are left to expire.
- **FR-010**: When committing a document's collections fails part way after retries, the client MUST tell
  the caller which blobs were committed and which were not.
- **FR-011**: The client's memory MUST stay bounded by its options (block size and the number of open
  collections), whatever the size or number of documents (C3).

**Layout (C2)**

- **FR-012**: The options MUST let the caller set, per telemetry type: its folder name; the member dating it
  and its depth (year, month and day; or year and month); the members partitioning it after the date, in
  order; and the members giving its source and sequence. A type without them uses its name and no
  partition.
- **FR-013**: A blob's name MUST be the type's folder, then the date sections (`year={yyyy}/month={MM}` and,
  when dated to the day, `day={dd}`), then each partition as `{key}={value}`, then a file name.
- **FR-014**: Partition values MUST be escaped so different values never give the same section, with a named
  section for a missing value.
- **FR-015**: A file name MUST carry the source, the telemetry type and the first and last sequence values of
  the collection, and an extension saying its format and compression; blobs carry a content type and
  encoding ADX's external tables accept.
- **FR-016**: Before committing, the client MUST look in the blob's partition for committed blobs from the
  same source and type whose ranges overlap its own, where a range whose first value is only the previous
  range's last is no overlap; a commit MUST NOT overwrite a committed blob.
- **FR-017**: When a collection's range equals or lies inside a committed range, the client MUST skip its
  commit and report it as resent or already committed; when it covers committed ranges, the client MUST
  commit it and report the blobs it overlaps. The outcome of every collection (committed, skipped,
  overlapping) MUST be returned to the caller.

**Documentation and tests (D0, A3, A4)**

- **FR-018**: The README MUST show how to create the client and upload a document, the layout per telemetry
  type in the form an external table declares it, what is committed after a document fails or is resent,
  and the options; every example is a test.
- **FR-019**: Every public member MUST have XML docs; each public type in the data model MUST name the SDK
  piece it builds on (C0) and its Java or Python counterpart, or be listed as .NET only (C4).
- **FR-020**: Each test MUST check one behaviour, label Arrange, Act and Assert, and use a mock transport or
  a local listener, with masked samples only; memory bounds are checked by performance tests.

**The StanForD bridge (A1)**

- **FR-021**: Forestry.ADX.StanForD MUST offer `UploadHarvestingAsync` on the client, uploading one
  Harvesting document from a `Stream` or a `PipeReader` with the Harvesting preset, and
  returning `ClientResult<Upload>`.
- **FR-022**: The Harvesting preset MUST set the deserialize options, the Stem and Log layouts (folder,
  date to the day, contract partition, machine source, stem key sequence) and the block and target sizes;
  `AddHarvesting()` on the client options MUST let the caller adjust any of them.
- **FR-023**: Forestry.ADX.StanForD MUST reference Forestry.ADX and Forestry.StanForD only.

### Key Entities

- **AzureDataExplorerClient**: uploads documents; holds the container URL, the pipeline and the options.
- **AzureDataExplorerClientOptions**: System.ClientModel's pipeline options, plus the presets added to it
  (e.g. Harvesting).
- **Document kind**: what one kind of document needs to be uploaded: its deserialize options, its
  telemetry type layouts, the block size and the collections' target size. A preset is a document kind
  the bridge sets up.
- **Telemetry type layout**: per telemetry type, its folder name, its date member and depth, its partition
  members in order, and its source and sequence members.
- **Collection**: telemetries of one type and one partition, streamed as blocks, then committed with its
  document or left uncommitted.
- **Upload**: what the upload of one document did: per collection, its blob name and whether it was
  committed, skipped as resent or already committed, or committed overlapping other blobs (named).
- **Blob name**: `{folder}/year={yyyy}/month={MM}[/day={dd}]/{key}={value}…/{source}-{type}-{first}-{last}.{extension}`.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A developer who knows the Azure SDK uploads Harvesting documents to their container from the README's
  first example in under 10 minutes.
- **SC-002**: Every telemetry of an uploaded document is in exactly one committed blob, of its type and
  partition.
- **SC-003**: An external table declared from the README's layout section reads every blob the client
  committed for its type, checked once by hand against a real ADX cluster before the spec is Implemented.
- **SC-004**: After a failed, cancelled or stopped document, nothing of it is committed.
- **SC-005**: In the tests, a resent or partial document is skipped and reported every time, and
  consecutive Harvesting documents are never reported as overlapping.
- **SC-006**: Peak memory does not grow with the input size in the performance tests.
- **SC-007**: The default test run finishes without network access; every README example passes as a test;
  no missing-docs warning.

## Assumptions

- ADX reads the blobs as external tables; it is not called by the client (developer, 2026-12-02, to be
  confirmed later). Calling ADX would be an amendment of C1 or a package of its own.
- JSON Lines, compressed with gzip, is the format during the POC; Parquet comes later through the same
  collections. Compressing block by block so the blob stays one valid gzip stream is settled in the plan.
- Months and days are written with two digits (`month=02`, `day=07`), so folders sort by date.
- The date of a telemetry is a member of the telemetry (e.g. when a stem was harvested), never the time it
  was uploaded.
- Sequence values grow within a source (e.g. StanForD stem keys per machine), so a first and last value
  describe a collection's range.
- One collection set per document: collections do not span documents in this spec.
- A document in memory is uploaded through a `Stream` over it (e.g. `MemoryStream`); no overload for
  memory in this spec.
- Uploading is asynchronous only; the container exists, and the client does not create it.
- What the resend check misses (e.g. the same telemetries from different sources) is combed out by
  pre-washing before ADX's tables.
- Forestry.Core 1.0.0-rc.1, Forestry.Serialization and Forestry.Serialization.JsonLines are referenced as
  projects; the client is not released in this spec. The bridge Forestry.ADX.StanForD is set up in this
  spec, beside Forestry.ADX in `sdk/adx/`.
- Forestry.ADX's own tests use telemetry types of their own; masked StanForD samples are used in the
  bridge's tests.

## Out of scope

- Calling ADX: management commands, queued ingestion, defining external tables.
- A SAS URL or shared key instead of a token credential.
- Several documents in one call (a directory, a list): the caller enumerates and uploads each.
- File paths and file names: the caller opens the file as a stream; an option checking file extensions
  may come later.
- Collections spanning several documents; replaying documents already uploaded.
- Other block blob characteristics (e.g. appending blocks to a committed blob, access tiers): later.
- Parquet; formats other than JSON Lines.
- Diagnostics and metrics of the client (a later diagnostics extension).
- Releasing Forestry.ADX to a feed.
