# Feature Specification: Collections of telemetries to Blob Storage for ADX

**Feature Branch**: `adx-setup`

**Created**: 2026-12-02

**Status**: Implemented (2026-12-03); the manual check against a real ADX cluster (SC-003, tasks T062) is still to be done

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
  users sometimes load partial or concatenated documents. A name carrying the source, the document's creation
  time and the first sequence value identifies a collection; a resent document cannot overwrite its blobs,
  and telemetries repeated in other documents are for spec 002's manifest (research R18).
- **Identity is only as global as StanForD's** (developer, 2026-12-02): StanForD (Skogforsk) supports
  globally unique identifiers only in theory; a machine user id might be unique within a contract. Names
  are built from it anyway, and the README says plainly what that does and does not guarantee.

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
- Q: How is a collection's blob named? → A: `{machine user id}-{sequence start}-{sequence end}`, for stems
  and logs alike; stem and log sequence keys from the same machine are unique. Uniqueness beyond that is
  the user's to solve: StanForD supports globally unique ids only in theory, and a machine user id might
  be global within a contract; the README documents it well.
- Q: Is the overlap check (Q on overlaps above) part of this spec? → A: No: it becomes an opt-in later.
  This spec only refuses to overwrite a committed blob, so a resent document with the same range is
  reported as already uploaded. The actions agreed above stand for that later opt-in.
- Q: How are partition values and names escaped? → A: They are not: blob names use only `a-z`, `A-Z`,
  `0-9`, `=`, `/`, `-` and `.`, which avoids escaping entirely; this should not be a major problem.
- Q: How are collections compressed while streamed as blocks? → A: Each block may be its own gzip member;
  Blob Storage concatenates the blocks into one blob, concatenated gzip members are one valid gzip file,
  and ADX reads gzip JSON Lines.
- Q: Where does `UploadHarvestingAsync` live? → A: An extension method on the client, in the bridge.
- Q: Blocks are put to a blob name that must be known when the first block is put, while a collection's
  last sequence value is known only when it closes; how is a blob named? → A: `{source}-{first}` (e.g.
  `{machine user id}-{first stem key}`), known when the collection opens; the range (first and last) goes
  in the blob's metadata, set when the block list is committed. Supersedes `{start}-{end}` in the name.
- Q: How do upload options say where telemetries go? → A: Through an abstraction in Forestry.ADX, a
  blob definition, implemented by each bridge (e.g. a Harvesting blob definition in Forestry.ADX.StanForD). How
  efficiently it builds paths and names is the implementation's: for StanForD Harvesting, Forwarding and
  Quality, the date and the machine are the same for the whole document (from its header), so a path is
  interpolated once per contract and cached; a contract usually appears once per document. A blob name is
  built when a collection opens (the first telemetry of a partition, then each time the target size is
  reached); blocks reuse their collection's name.
- Q: Should the settings for a kind of document and the blob definition share a suffix such as `Policy`? → A:
  No: "policy" already means pipeline policies (per call) and deserialization policies (per value). The
  settings passed to an upload are `UploadOptions`, as the Azure SDK names a call's settings, held by name
  in the client options' `Uploads`; the blob definition keeps its role name, `BlobDefinition`.
- Q: Layout or definition? → A: `BlobDefinition` (developer, 2026-12-03), to match Forestry.Serialization's
  `TypeDefinition` and `PropertyDefinition`: it defines where a telemetry's blob goes. "Layout" stays the
  word for the folders ADX declares an external table over (C2); the bridge's is `HarvestingBlobDefinition`. The developer expects a blob definition to hold more later and,
  like type definitions, to be created and cached by factories.
- Q: Documents from one machine can start with the same stem and hold more each time; how are their blobs told
  apart? → A: By the document's creation time in the name: `{source}-{created}-{first}` (developer,
  2026-12-03). Supersedes `{source}-{first}`, which lost stems in the samples (research R9). Repeated
  telemetries are stored again until the manifest of spec 002 (research R18).
- Q: What are the result's types called? → A: `UploadResult`, listing `UploadedBlob`s (developer, 2026-12-03; were
  `Upload` and `UploadedCollection`). Not "operation", which in the Azure SDK is long-running and polled; not
  "block", since a blob is made of many. A collection is the telemetries gathered before they are a blob.
- Q: What says whether a blob was committed? → A: `UploadedBlob.ResponseType`, an `UploadResponseType` (developer,
  2026-12-03; was `Outcome`): the kind of response Blob Storage gave to the blob's commit.
- Q: Ingest or upload? → A: Upload (`UploadAsync`, `UploadHarvestingAsync`): in ADX, ingestion means
  copying into its tables, which the client does not do.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Create the client and upload a document (Priority: P1)

A client developer creates an `AzureDataExplorerClient` from a Blob Storage container's URL, a credential
(e.g. `DefaultAzureCredential`) and options. They upload one document, from a `Stream` or a `PipeReader`,
with upload options: the deserialize options and the blob definition for that kind of document. The
client deserializes the document, streams one collection per telemetry type as JSON Lines in blocks,
commits each collection as a blob once the whole document has been read, and returns
`ClientResult<UploadResult>` explaining what was uploaded.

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

Upload options have a blob definition: given a telemetry, it says which partition the telemetry goes to (a
path such as `stem/year=2026/month=12/day=02/contract=A`), or that it is left out; given a partition and
the first telemetry of a collection, it names the blob; given a telemetry, it gives its sequence value.
The blob definition is an abstraction in Forestry.ADX, implemented by bridges, which decide how to build and cache
paths and names. A document spanning several days or contracts gives one collection per partition. The
README shows how a blob definition's paths are declared in an ADX external table.

**Why this priority**: External tables are defined over the layout, and ADX prunes partitions by it;
telemetries are historical, so most queries select by date first.

**Independent Test**: With a test blob definition partitioning by day and contract, upload a test document holding
readings of two days and two contracts and check the blob names: one blob per day and contract, each
under the path the blob definition gave.

**Acceptance Scenarios**:

1. **Given** a blob definition partitioning by day and contract, **When** a document with telemetries of two
   contracts on one day is uploaded, **Then** there are two blobs, one under each contract's path, and no
   telemetry is in the wrong one.
2. **Given** a blob definition that gives the same partition instance for consecutive telemetries, **When** a document
   is uploaded, **Then** the client asks the blob definition for a path once per partition and for a name once per
   collection, not per telemetry or per block.
3. **Given** a blob definition that leaves a telemetry out (no partition), **When** a document is uploaded, **Then**
   that telemetry is in no blob, and the result counts the telemetries left out per type.
4. **Given** a path or a blob name holding a character other than `a-z`, `A-Z`, `0-9`, `=`, `/`, `-` and `.`
   (e.g. a space, `å`, `?`), **When** the blob definition gives it, **Then** the upload fails before anything is
   committed, with an error naming the telemetry type, the path or name and the character; nothing is
   escaped.
5. **Given** a new blob definition for every upload, **When** two documents are uploaded with the same upload options,
   **Then** nothing one blob definition cached reaches the other.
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

### User Story 4 - Names that identify a collection (Priority: P2)

Each blob's name carries the source, the document's creation time and the first value of its telemetries'
sequence: `{machine user id}-{created}-{first}`; the first and last values read are in the blob's metadata.
A machine resending a document gives the same names, and since a commit never overwrites a committed blob, the resent
collections are reported as already uploaded rather than duplicated. A later document repeating some of the
telemetries has another creation time, so it is stored in full: nothing is lost, and the repeated ones are
stored again until the manifest (spec 002). The README explains how far such a name identifies a collection:
StanForD's identifiers are globally unique only in theory, and a machine user id might be unique within a
contract.

**Why this priority**: Resent documents are common in production; names that identify collections keep
exact resends out of ADX without losing telemetries, but the first stories work without it.

**Independent Test**: Upload a document, then the same document again, and check that the first is
committed, the second's collections are reported as already uploaded, and the first's blobs are unchanged.

**Acceptance Scenarios**:

1. **Given** a blob definition naming blobs `{source}-{created}-{first}`, **When** a collection is committed, **Then** its blob's
   name is that with its extension, and its metadata holds the first and last sequence values it holds.
2. **Given** a document already committed, **When** the same document is uploaded again, **Then** its
   commits are refused by Blob Storage, the committed blobs are unchanged, and the result reports each
   collection as already uploaded.
3. **Given** a committed document, **When** a later document from the same source starts with the same
   telemetry and holds more, **Then** it is committed under its own name and no telemetry is lost; the README
   says the repeated ones are stored again until the manifest.
4. **Given** the README, **When** a reader looks for what a name guarantees, **Then** it says StanForD's
   identifiers are globally unique only in theory, that a machine user id might be unique within a
   contract, and that the user solves uniqueness beyond that.

---

### User Story 5 - Harvesting in one call (Priority: P1)

A developer adds Forestry.ADX.StanForD, creates the client, and uploads Harvesting documents in one call,
`UploadHarvestingAsync`, an extension method on the client, from a `Stream` or a `PipeReader`. The
Harvesting preset sets everything: StanForD Harvesting's deserialize options; the Harvesting blob definition (Stem
and Log under `stem` and `log`, by the document's creation date to the day and by contract, named by
machine user id, creation time and first stem key, a path interpolated once per contract and document); and block and
target sizes. `AddHarvesting()` on
the client options adjusts the preset when the defaults do not fit. Forwarding and Quality follow the same
way once Forestry.StanForD reads them.

**Why this priority**: It is what the user does; without it every user writes the blob definitions by hand.

**Independent Test**: With a mock transport, upload a masked Harvesting document with
`UploadHarvestingAsync` and nothing else set, and check the Stem and Log blobs, their names and the result.

**Acceptance Scenarios**:

1. **Given** a client with default options, **When** `UploadHarvestingAsync` uploads a masked Harvesting
   document from a `Stream`, **Then** Stem and Log blobs are committed under
   `{stem|log}/year=…/month=…/day=…/contract=…/{machine user id}-{created}-{first stem key}…`, with the first and last
   stem keys in their metadata, and the result lists them.
2. **Given** the same Harvesting document as a `PipeReader`, **When** `UploadHarvestingAsync` uploads it,
   **Then** the blobs are the same as from the `Stream`.
3. **Given** `AddHarvesting()` with an adjusted target size or partition, **When** Harvesting is uploaded,
   **Then** the adjustment is used and the rest of the preset kept.
4. **Given** the bridge, **When** its references are listed, **Then** they are Forestry.ADX and
   Forestry.StanForD only (A1).

---

### User Story 6 - The README and the samples show the way (Priority: P3)

A developer opens Forestry.ADX's README and learns how to create the client, how blocks, partitions and the
blob definition work, how to declare the matching external table in ADX, what happens when a document fails or is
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
- A telemetry the blob definition has no partition for is left out and counted in the result.
- The credential fails to give a token: the call fails before any block is put, and the exception says the
  credential failed without carrying its secrets.
- Blob Storage refuses a call that retrying cannot fix (403, a missing container): the document fails with
  System.ClientModel's `ClientResultException`; nothing of it is committed.
- Committing a document's blobs fails part way (one block list is committed, the next fails after its
  retries): the caller learns which blobs were committed and which were not; the uncommitted blocks
  expire.
- The same document uploaded twice at the same time: both write blocks under the same name; at most one
  commit wins, and the other is reported as already uploaded.
- A collection whose telemetries have no source or sequence value: its name uses the form the README names
  for a missing value, made only of the allowed characters.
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
  from a `Stream` or a `PipeReader`, with upload options (deserialize options, blob definition, sizes), observing the deserialization with an observer of its own added through
  `AsyncObservers`, and return `ClientResult<UploadResult>`. It MUST NOT take file paths, enumerate files or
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

- **FR-012**: Forestry.ADX MUST define a blob definition abstraction: for a telemetry, its partition or none
  (left out); for a partition, its path; for a partition and a collection's first telemetry, the blob's
  name; for a telemetry, its sequence value. Upload options MUST create a new blob definition for every upload, so
  a blob definition may cache for one document.
- **FR-013**: The client MUST keep one collection per partition the blob definition gives (the same partition
  instance, the same collection), MUST ask for a partition's path once and for a blob's name once per
  collection, and MUST NOT ask for names per block. A blob's full name is the path, `/`, the name and the
  extension.
- **FR-014**: Paths and names MUST be made only of `a-z`, `A-Z`, `0-9`, `=`, `/`, `-` and `.`; any other
  character MUST fail the upload before anything is committed, naming the type, the path or name and the
  character. Nothing is escaped. An empty, `.` or `..` part, and a blob name used twice in one upload, fail the same way. Layouts follow the `key=value` form, date first (clarified).
- **FR-015**: A blob's name, as blob definitions give it, is `{source}-{created}-{first}` (e.g. `{machine user id}-{created}-{first stem
  key}`, the document's creation time in UTC as `yyyyMMddTHHmmssZ`), and the client adds an extension saying its format and compression; the blob's metadata MUST hold the first and last sequence
  values, set when its block list is committed; blobs carry a content type ADX's external tables accept.
- **FR-016**: A commit MUST NOT overwrite a committed blob; a collection whose blob already exists MUST be
  reported as already uploaded, and the committed blob left unchanged.
- **FR-017**: The outcome of every collection (committed, already uploaded, not committed after a failure)
  MUST be returned to the caller.

**Documentation and tests (D0, A3, A4)**

- **FR-018**: The README MUST show how to create the client and upload a document, the blob definition per telemetry
  type in the form an external table declares it, what is committed after a document fails or is resent,
  how blobs are named and why (the same document sent again gets the same name, so it is not stored twice;
  the creation time keeps a later document's new telemetries from being lost), why the name alone is not safe
  against duplicates (telemetries repeated in a later document are stored again, hence the manifest of spec
  002; StanForD's ids are globally unique only in theory; a machine user id might be unique within a
  contract), and the options; every example is a test.
- **FR-019**: Every public member MUST have XML docs; each public type in the data model MUST name the SDK
  piece it builds on (C0) and its Java or Python counterpart, or be listed as .NET only (C4).
- **FR-020**: Each test MUST check one behaviour, label Arrange, Act and Assert, and use a mock transport or
  a local listener, with masked samples only; memory bounds are checked by performance tests.

**The StanForD bridge (A1)**

- **FR-021**: Forestry.ADX.StanForD MUST offer `UploadHarvestingAsync` as an extension method on the client,
  uploading one
  Harvesting document from a `Stream` or a `PipeReader` with the Harvesting preset, and
  returning `ClientResult<UploadResult>`.
- **FR-022**: The Harvesting preset MUST set the deserialize options, the Harvesting blob definition and the block
  and target sizes; `AddHarvesting()` on the client options MUST let the caller adjust any of them. The
  Harvesting blob definition MUST put Stem and Log under `stem` and `log`, partition them by the document's
  creation date (UTC, to the day) and contract, name them `{machine user id}-{created}-{first stem key}`, use the
  stem key as the sequence of both, and build each path once per contract and document.
- **FR-023**: Forestry.ADX.StanForD MUST reference Forestry.ADX and Forestry.StanForD only.

### Key Entities

- **AzureDataExplorerClient**: uploads documents; holds the container URL, the pipeline and the options.
- **AzureDataExplorerClientOptions**: System.ClientModel's pipeline options, plus the presets added to it
  (e.g. Harvesting).
- **Upload options**: what one kind of document needs to be uploaded: its deserialize options, a factory
  of its blob definition, the block size and the collections' target size. A preset is upload options the
  bridge sets up.
- **Blob definition**: per upload, says for each telemetry its partition (or none), and is implemented by
  bridges; it may cache for one document.
- **Blob partition**: a path within the container, the blob names of its collections, and the sequence
  value of its telemetries.
- **Collection**: telemetries of one type and one partition, streamed as blocks, then committed with its
  document or left uncommitted.
- **Upload result**: what the upload of one document did: per blob, its name and whether it was
  committed or already uploaded; per type, the telemetries left out.
- **Blob name**: `{path}/{name}.{extension}`, e.g.
  `stem/year=2026/month=12/day=02/contract=A/M7-20261202T101500Z-101.jsonl.gz`, with
  the first and last sequence values in its metadata,
  made only of `a-z`, `A-Z`, `0-9`, `=`, `/`, `-` and `.`.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A developer who knows the Azure SDK uploads Harvesting documents to their container from the README's
  first example in under 10 minutes.
- **SC-002**: Every telemetry of an uploaded document is in exactly one committed blob, of its type and
  partition.
- **SC-003**: An external table declared from the README's layout section reads every blob the client
  committed for its type, checked once by hand against a real ADX cluster before the spec is Implemented.
- **SC-004**: After a failed, cancelled or stopped document, nothing of it is committed.
- **SC-005**: In the tests, a document uploaded twice leaves its first blobs unchanged and reports the
  second's collections as already uploaded, every time.
- **SC-006**: Peak memory does not grow with the input size in the performance tests.
- **SC-007**: The default test run finishes without network access; every README example passes as a test;
  no missing-docs warning.

## Assumptions

- ADX reads the blobs as external tables; it is not called by the client (developer, 2026-12-02, to be
  confirmed later). Calling ADX would be an amendment of C1 or a package of its own.
- JSON Lines, compressed with gzip, is the format during the POC; Parquet comes later through the same
  collections. Each block may be a gzip member of its own: concatenated, they are one valid gzip file.
- Layouts write months and days with two digits (`month=02`, `day=07`), so folders sort by date.
- StanForD's creation date (`HarvestingCreationTime`, from the header's `CreationDate`, in UTC) and machine
  user id are the same for every telemetry of a document; the contract may vary but usually does not
  (2 of 254 sample documents, research R9).
- The date of a telemetry is a member of the telemetry (e.g. when a stem was harvested), never the time it
  was uploaded.
- Sequence values identify a telemetry within its source but need not grow (StanForD stem keys are unique per
  machine, not sequential; a log's key restarts per stem): the first and last in metadata are the first and
  last read, not a range (research R9).
- One collection set per document: collections do not span documents in this spec.
- A document in memory is uploaded through a `Stream` over it (e.g. `MemoryStream`); no overload for
  memory in this spec.
- Uploading is asynchronous only; the container exists, and the client does not create it.
- What names do not catch (partial and concatenated documents, the same telemetries under other names) is
  combed out by pre-washing before ADX's tables, until the manifest (spec 002).
- Forestry.Core 1.0.0-rc.1, Forestry.Serialization and Forestry.Serialization.JsonLines are referenced as
  projects; the client is not released in this spec. The bridge Forestry.ADX.StanForD is set up in this
  spec, beside Forestry.ADX in `sdk/adx/`.
- Forestry.ADX's own tests use telemetry types of their own; masked StanForD samples are used in the
  bridge's tests.

## Out of scope

- Calling ADX: management commands, queued ingestion, defining external tables.
- A SAS URL or shared key instead of a token credential.
- Several documents in one call (a directory, a list): the caller enumerates and uploads each.
- Leaving out telemetries already stored by other documents (resent in part, cumulative or concatenated):
  spec 002, with a manifest per machine and a lease on it (developer, 2026-12-03; research R18). It replaces
  the opt-in overlap check clarified above.
- Appending blocks to committed blobs up to a size ADX prefers, rather than finishing a blob with its
  single document (developer, 2026-12-03): likely soon, with getting the ADX settings right in
  Forestry.ADX.StanForD; handling duplicates across appended documents is an open problem then (research
  R16). In this spec every blob holds one document's collection, and blobs are small.
- File paths and file names: the caller opens the file as a stream; an option checking file extensions
  may come later.
- Collections spanning several documents; replaying documents already uploaded.
- Other block blob characteristics (e.g. appending blocks to a committed blob, access tiers): later.
- Parquet; formats other than JSON Lines.
- Uploading without compression, for blobs that can be read as they are (research R5).
- Diagnostics and metrics of the client (a later diagnostics extension).
- Releasing Forestry.ADX to a feed.
