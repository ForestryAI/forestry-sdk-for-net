# Research: Collections of telemetries to Blob Storage for ADX

Decisions for spec 001. Each: decision, rationale, alternatives. **Found** marks what was read in the
SDK's code or System.ClientModel 1.17.0 (2026-12-02). **Developer** marks decisions the developer made while
planning (2026-12-02). The developer agreed the plan, including R3, R7 and R11 as drafted (2026-12-02).

## R1 - References

- **Decision**: Forestry.ADX references Forestry.Serialization.JsonLines (which brings
  Forestry.Serialization) and Forestry.Core (which brings System.ClientModel 1.17.0), as projects, already
  in its `.csproj`. Forestry.ADX.StanForD references Forestry.ADX and Forestry.StanForD (which brings
  Forestry.Serialization.Xml), as projects. Tests only: xUnit as in the other silos, and Azure.Identity in
  the README tests (R13).
- **Rationale**: A1 (constitution 1.1.0).
- **Alternatives considered**: Azure.Storage.Blobs (A1 forbids; a second pipeline with its own retries).

## R2 - Credential and pipeline

- **Found**: System.ClientModel 1.17.0 has `AuthenticationTokenProvider` and
  `BearerTokenPolicy(AuthenticationTokenProvider tokenProvider, string scope)`. Azure.Core 1.48.0 and
  later accept a `TokenCredential` (e.g. `DefaultAzureCredential`) where an `AuthenticationTokenProvider`
  is expected.
- **Decision**: `AzureDataExplorerClient(Uri container, AuthenticationTokenProvider credential,
  AzureDataExplorerClientOptions? options = null)` builds its pipeline once with
  `ForestryClientPipeline.Create(options, typeof(AzureDataExplorerClient).Assembly, …)`, adding
  `new BearerTokenPolicy(credential, "https://storage.azure.com/.default")` per try, so each retry gets a
  fresh token when the old one expired. The caller's options are cloned by Forestry.Core, never changed.
- **Rationale**: FR-001, FR-002, S0; per try is where the Azure SDK puts its bearer token policy.
- **Alternatives considered**: per call (an expired token would fail every retry); taking
  `TokenCredential` (A1 forbids Azure.Core).

## R3 - Blob Storage calls

- **Decision**: three REST calls, each through the pipeline, each with `x-ms-version: 2025-01-05` (the
  version Forestry.Core's README already shows):
  - **Put Block**: `PUT {container}/{blob}?comp=block&blockid={id}` with the block's bytes.
  - **Put Block List**: `PUT {container}/{blob}?comp=blocklist` with
    `<BlockList><Latest>{id}</Latest>…</BlockList>`, and the headers `If-None-Match: *` (never overwrite,
    FR-016), `x-ms-blob-content-type: application/x-ndjson`, and the metadata `x-ms-meta-first`,
    `x-ms-meta-last` and `x-ms-meta-count` (FR-015).
  - No other call in this spec (no listing: the overlap check is a later opt-in).
- **Decision**: a Put Block List refused because the blob exists (409 `BlobAlreadyExists`, or 412
  `ConditionNotMet`; both are taken as "exists") is the outcome **already uploaded**, not an error. Neither
  status is retried by System.ClientModel's classifier.
- **Decision**: no `Content-Encoding: gzip` on the blob: the `.gz` extension says it is compressed (R5), and
  a content encoding would make some downloaders decompress it silently. **Agreed** (developer,
  2026-12-02); still checked against a real ADX external table before the spec is Implemented (SC-003).
- **Rationale**: FR-003 (REST only), FR-015, FR-016.
- **Alternatives considered**: Put Blob for small collections (a second path to test; blocks work for
  any size); Put Block From URL (not needed without staging; spec clarification, option A).

## R4 - Block IDs

- **Decision**: each upload (one document) gets a `Guid`; a block's ID is the base64 of
  `{upload guid:N}{block index:D6}`, 38 ASCII characters, so every ID of a blob has the same length, as
  Blob Storage requires. Block indexes start at 0 per collection; a blob holds at most 50,000 blocks, far
  above the target size over the block size (R6).
- **Rationale**: uncommitted blocks belong to a blob name, and two uploads of the same document use the
  same name; IDs unique per upload keep them from overwriting each other's blocks, and only one commit wins
  (spec edge case). The blob name's uniqueness is the user's (developer); block IDs are the client's.
- **Alternatives considered**: indexes alone (two concurrent uploads of one name would overwrite each
  other's uncommitted blocks).

## R5 - Gzip per block

- **Developer**: Blob Storage concatenates the blocks into one blob, concatenated gzip members are one
  valid gzip file, and ADX reads gzip JSON Lines.
- **Decision**: each block is one gzip member: the collection's uncompressed JSON Lines bytes are gathered
  up to the block size, compressed with `GZipStream` (`CompressionLevel.Fastest`) into a member, and put.
  Blobs are named `….jsonl.gz`. Tests decompress committed blobs with .NET's `GZipStream`, which reads
  concatenated members.
- **Rationale**: FR-006, FR-013, Q1; nothing larger than one block is held.
- **Alternatives considered**: one gzip stream across blocks (its state would span calls and could not be
  abandoned cleanly); no compression (larger blobs, slower external tables).

## R6 - Collections in the observer

- **Decision**: an internal `BlobCollectionObserver : IAsyncObserver<Telemetry>`, one per upload:
  - **OnNextAsync**: asks the upload's layout for the telemetry's partition (R8); none → counted as left
    out. Collections are found by the partition instance (reference equality, the last one checked first),
    so a layout returning the same instance costs no string work. A new partition's path is read and
    checked once (R8); a new collection's blob name is asked for and checked once, when it opens. A
    collection writes through a `BoundedTelemetryStream` (target size, R10) over a
    buffer; after each telemetry (`SerializeAsync`), when the buffer reaches the block size it is compressed
    and put (R5), and the buffer reused. When `IsFull`, the collection closes: its last block is put and its
    block list kept for the commit; the next telemetry of that (type, partition) opens a new collection.
  - **OnCompletedAsync**: closes every open collection, then commits every closed collection's block list
    in the order they were opened, one at a time, recording each outcome (R11).
  - **OnErrorAsync**: drops every buffer; nothing is committed, and the blocks put expire (FR-009).
- **Decision**: each collection tracks its first and last sequence values (from the partition's
  `GetSequence`) and its count while it is written; the blob name is asked for when it opens, from its
  first telemetry, and reused by every block put.
- **Rationale**: the deserialization awaits each observer call, so a slow Put Block slows reading rather
  than filling memory (C3). Memory is bounded by open collections × (block size + its compressed copy).
- **Alternatives covered**: putting blocks in parallel (later, as an option; the simplest bounded design
  first).

## R7 - How the client gets its observer into a shared deserialization

- **Found**: `DeserializeOptions.AsyncObservers` holds factories called once per deserialization, when its
  enumeration starts; a factory returning null skips that deserialization; options lock once used, and one
  set of upload options' deserialize options is shared by every upload with them.
- **Decision**: upload options add one factory to its deserialize options when it is first used. The
  client sets the current upload in an `AsyncLocal<BlobCollectionObserver?>` before enumerating, and the
  factory returns it (or null outside an upload, so the same options stay usable elsewhere). The client
  enumerates `DeserializeAsync(Stream | PipeReader, options, cancellationToken)` to the end, discarding
  the telemetries: the observer has them.
- **Rationale**: C0 (through observer factories); options are built once per upload options, not per upload.
- **Alternatives considered**: new deserialize options per upload (rebuilds the definitions' caches every
  time); the client consuming the enumeration without an observer (equal in effect, but C0 names the
  observer factories, and #141 built them for this client). **Agreed** (developer, 2026-12-02).

## R8 - The blob layout abstraction

- **Developer**: the layout is an abstraction in Forestry.ADX, implemented in the bridge; how efficient
  its interpolated strings are is up to the implementation. For StanForD the date and the machine come
  from the document's header, so a path is interpolated once per contract (usually once per document) and
  cached; names are needed when a collection opens, not per block.
- **Decision**: two abstract classes in Forestry.ADX:

  ```csharp
  public abstract class BlobLayout                          // a new instance per upload (R10)
  {
      public abstract BlobPartition? GetPartition(Telemetry telemetry);   // every telemetry; null = left out
  }

  public abstract class BlobPartition                       // one instance per partition within a document
  {
      public abstract string Path { get; }                  // "stem/year=2026/month=12/day=02/contract=A"
      public abstract string GetBlobName(Telemetry first);  // when a collection opens: "M7-101"
      public abstract long GetSequence(Telemetry telemetry); // every telemetry, for first/last metadata
  }
  ```

  Abstract classes rather than interfaces, so members can be added later with defaults (.NET's guidance
  for public extension points).
- **Decision**: the client adds the extension (`.jsonl.gz`); a blob's full name is `{Path}/{name}.jsonl.gz`.
  It checks each path once per partition and each name once per collection against the allowed characters
  `a-z`, `A-Z`, `0-9`, `=`, `/`, `-`, `.` (developer); any other character fails the upload before anything
  is committed, with an `InvalidOperationException` naming the telemetry type, the path or name and the
  character. Nothing is escaped. Empty paths or names, or a path starting or ending with `/`, fail alike.
- **Rationale**: FR-012 to FR-015, C2; the client stays free of any standard (A1), and the work per
  telemetry is whatever the layout makes it.
- **Alternatives considered**: a typed builder of folder, date depth and partition members (the first
  plan: generic, but a string per telemetry, and it cannot use what a standard knows, such as a header
  shared by the whole document); three delegates (no place for a per-document cache).

## R9 - The Harvesting layout and identity

- **Found**: `Stem` and `Log` both carry `HarvestingCreationTime` (the header's `CreationDate`, in UTC),
  `MachineUserID` (the document's machine), `OperationalContractNumber` and `StemKey`. The first two are
  the same for every telemetry of a document.
- **Developer**: StanForD (Skogforsk) supports globally unique identifiers only in theory; a machine user id
  might be global within a contract; stem and log sequence keys from one machine are unique. Uniqueness
  beyond the name is the user's.
- **Decision**: `HarvestingLayout : BlobLayout` in Forestry.ADX.StanForD. For each telemetry: a Stem or a
  Log (anything else → null); if its contract equals the previous telemetry's of that type, the previous
  partition; else a dictionary by contract per type; on a miss, one interpolation:
  `$"{folder}/year={t:yyyy}/month={t:MM}/day={t:dd}/contract={contract}"` with `t` the creation time in
  UTC, and the name prefix `$"{MachineUserID}-"`. `GetBlobName` is `prefix + StemKey`; `GetSequence` is
  `StemKey`, for logs too (a log's stem key). A missing contract fails earlier, in Forestry.StanForD's own
  policies.
- **Decision**: the README's "Identity" section says what a name guarantees and what not, and that a
  concatenated document starting where a committed one starts is reported as already uploaded until the
  overlap check exists.
- **Rationale**: FR-015, FR-018, FR-022, US4, US5.

## R10 - Upload options, presets and defaults

- **Decision**: `UploadOptions` holds a kind of document's `DeserializeOptions`, its `SerializeJsonLinesOptions`, a
  `Func<BlobLayout>` (`CreateLayout`) creating a layout for every upload, `BlockSize` (default 4 MiB, uncompressed) and `TargetSize` (default 100 MiB, uncompressed).
  `AzureDataExplorerClientOptions.Uploads` holds upload options by name; a preset is named upload
  options a bridge adds.
- **Decision**: `UploadAsync(Stream | PipeReader document, UploadOptions options, CancellationToken)` in
  Forestry.ADX. The bridge adds `AddHarvesting(this AzureDataExplorerClientOptions, Action<UploadOptions>?)`
  (adds or adjusts the upload options named `Harvesting`) and `UploadHarvestingAsync(this AzureDataExplorerClient,
  Stream | PipeReader, CancellationToken)` (developer: an extension method), which uses the options'
  `Harvesting` upload options, or the default preset when none were added.
- **Decision**: the Harvesting preset: `new DeserializeXmlOptions().AddHarvesting()`,
  `new SerializeJsonLinesOptions().AddHarvesting()`, `() => new HarvestingLayout()` (R9).
- **Rationale**: FR-004, FR-021, FR-022; the user writes nothing but the client and the call.
- **Alternatives considered**: block size counted compressed (unknown until compressed; uncompressed is
  what the bounded writer counts).

## R11 - The result

- **Decision**: `Upload` lists the document's collections and, per telemetry type, the telemetries the
  layout left out. A collection has its blob name, telemetry type, first, last, count, and the outcome `Committed`, `AlreadyUploaded` or `NotCommitted` (with the status and error code of the
  refusing call). `UploadAsync` returns `ClientResult.FromValue(upload, lastResponse)`.
- **Decision**: a failure while reading (deserialization, cancellation, an early stop, an observer's
  exception, a block that cannot be put after retries) throws, and nothing is committed. A commit that fails
  after its retries does **not** throw: the collection is `NotCommitted` in the result, and the other
  commits still run, so the caller learns what is committed and what not (FR-010). **Agreed** (developer,
  2026-12-02).
- **Rationale**: FR-010, FR-017; once commits start, part of the document may be visible, so the result
  must say exactly what.
- **Alternatives considered**: throwing on the first failed commit (the caller would not know what was
  committed); an exception carrying the `Upload` (heavier, and still a partial success).

## R12 - Credentials out of sight

- **Decision**: the client writes no message containing a request's URL query or headers; errors name the
  blob, the call and the status only. A test runs failing uploads with a fake token and a container URL
  carrying a fake `sig`, and searches every exception message and `Upload` for both (S0, FR-005).

## R13 - Tests

- **Decision**: an in-memory Blob Storage handler (`FakeBlobStorage : HttpMessageHandler`) behind
  `HttpClientPipelineTransport`: it keeps uncommitted blocks per blob name and block ID, commits block
  lists, honours `If-None-Match: *`, records every request (method, URL, headers) and can be scripted to
  fail a call (503 once, 403 always). No network, no Azurite (A3).
- **Decision**: Forestry.ADX's tests use telemetry types of their own (`TestReading`), a small XML test
  document and a test layout (`TestLayout`, partitioning by day and contract, counting how often it is
  asked for paths and names); Forestry.ADX.StanForD's tests use the masked samples in `samples/stanford/documents` (A4).
- **Decision**: a fake `AuthenticationTokenProvider` returns a fixed token; the README tests construct a
  `DefaultAzureCredential` (Azure.Identity, tests only) and pass it to the client, without getting a token,
  showing the types fit.
- **Decision**: one performance test per package (trait `Category=Performance`): peak managed memory when
  uploading 1× and 10× the input, against the fake storage (C3, SC-006).

## R14 - Engineering

- **Decision**: new projects `sdk/adx/Forestry.ADX.StanForD/{src,test}` with its slnx, Directory.Build.props
  (`IsShippingLibrary`), CHANGELOG and README; a `build-test` entry in `ci.yml`. No pack or release entry
  for either package in this spec. Azure.Identity added to `eng/packaging/Directory.Packages.props`
  (tests only).

## R15 - README

- **Decision**: Forestry.ADX's README: quick start with `UploadHarvestingAsync` and
  `DefaultAzureCredential` (pointing to the bridge); how an upload works (blocks, commit after the whole
  document, 7-day expiry); layout and the matching external table (`.create external table … partition by
  … pathformat = …`, `dataformat = multijson`, gzip); identity (R9); results and failures; options and
  upload options. Forestry.ADX.StanForD's README: the Harvesting preset, every value it sets. Every code
  example is a test (D0).
