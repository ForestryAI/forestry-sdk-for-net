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
  - No other call in this spec (no listing: the manifest, R18, is spec 002's).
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
- **Later** (developer, 2026-12-03): turning compression off, so blobs can be read as they are while testing. The
  format decides whether it can: JSON Lines compressed by default, with the choice to turn it off; Parquet never
  wrapped in gzip, since it compresses inside the file and readers jump to parts of it. The file ending and the
  content type then come from the format too, so this fits best when Parquet arrives. The ending is part of the
  blob name: the same document uploaded both ways becomes two blobs, and ADX could read both. Readable blobs
  belong in a test container of their own.

## R6 - Collections in the observer

- **Decision**: an internal `TelemetryObserver : IAsyncObserver<Telemetry>`, one per upload:
  - **OnNextAsync**: asks the upload's blob definition for the telemetry's partition (R8); none → counted as left
    out. Collections are found by the partition instance (reference equality, the last one checked first),
    so a blob definition returning the same instance costs no string work. A new partition's path is read and
    checked once (R8); a new collection's blob name is asked for and checked once, when it opens. A
    collection writes through a `BoundedTelemetryStream` (target size, R10) over a
    buffer; after each telemetry (`SerializeAsync`), when the buffer reaches the block size it is compressed
    and put (R5), and the buffer reused. When `IsFull`, the collection closes: its last block is put and its
    block list kept for the commit; the next telemetry of that (type, partition) opens a new collection.
  - **OnCompletedAsync**: closes every open collection, which puts its last block. It commits nothing: another
    observer of the same deserialization can still fail here, and then nothing may be committed (R11).
  - **After the deserialization has ended**: the client has every collection's block list committed in the order
    they were opened, one at a time, recording each response type (R11). From the first commit on, cancelling has
    no effect, so the result always says what is visible.
  - **OnErrorAsync**: drops every buffer; nothing is committed, and the blocks put expire (FR-009).
- **Decision**: each collection tracks its first and last sequence values (from the partition's
  `GetSequence`) and its count while it is written; the blob name is asked for when it opens, from its
  first telemetry, and reused by every block put.
- **Rationale**: the deserialization awaits each observer call, so a slow Put Block slows reading rather
  than filling memory (C3). Memory is bounded by open collections × block size, plus one compressed block per upload.
- **Alternatives covered**: putting blocks in parallel (later, as an option; the simplest bounded design
  first).

## R7 - How the client gets its observer into a deserialization

- **Found**: `DeserializeOptions.AsyncObservers` holds factories called once per deserialization, when its
  enumeration starts; options lock once used. Options with enumeration policies, such as StanForD
  Harvesting's, read one document at a time: a second deserialization with them throws.
- **Decision**: upload options have a function creating deserialize options (`CreateDeserializeOptions`). Each
  upload has deserialize options to itself, with a factory returning its observer. Once its document is read they are
  kept for the next upload, so the function is called again only when uploads overlap, or after one that failed.
  Options the function returns that were used before are refused. The client enumerates
  `DeserializeAsync(Stream | PipeReader, options, cancellationToken)` to the end; the observer has the telemetries.
- **Rationale**: C0 (through observer factories); overlapping uploads work for every format; the definitions'
  caches are still built once when uploads follow each other. **Agreed** (developer, 2026-12-03).
- **Alternatives considered**: one shared set of deserialize options and an `AsyncLocal` finding the upload's
  observer (agreed 2026-12-02 and built first; overlapping Harvesting uploads would throw); new deserialize options
  per upload (rebuilds the caches every time); the client consuming the enumeration without an observer (equal in
  effect, but C0 names the observer factories, and #141 built them for this client).

## R8 - The blob definition abstraction

- **Developer**: the blob definition is an abstraction in Forestry.ADX, implemented in the bridge; how efficient
  its interpolated strings are is up to the implementation. For StanForD the date and the machine come
  from the document's header, so a path is interpolated once per contract (usually once per document) and
  cached; names are needed when a collection opens, not per block. Named `BlobDefinition` (2026-12-03, was
  `BlobLayout`) after Forestry.Serialization's `TypeDefinition`; the layout is the folders it produces.
- **Later** (developer, 2026-12-03): a blob definition is expected to hold more and, like type definitions,
  to be created and cached by factories. Today a new instance per upload is also its per-document cache
  (partitions per contract). If definitions are cached across uploads, that cache moves to per-upload state
  the client hands the definition (e.g. a context created per upload), and `CreateBlobDefinition` becomes a
  factory that may return a cached instance. Nothing in this spec blocks that: the client only calls
  `GetPartition` and the partition's members. Not in this spec.
- **Decision**: two abstract classes in Forestry.ADX:

  ```csharp
  public abstract class BlobDefinition                          // a new instance per upload (R10)
  {
      public abstract BlobPartition? GetPartition(Telemetry telemetry);   // every telemetry; null = left out
  }

  public abstract class BlobPartition                       // one instance per partition within a document
  {
      public abstract string Path { get; }                  // "stem/year=2026/month=12/day=02/contract=A"
      public abstract string GetBlobName(Telemetry first);  // when a collection opens: "M7-20261202T101500Z-101"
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
  telemetry is whatever the blob definition makes it.
- **Alternatives considered**: a typed builder of folder, date depth and partition members (the first
  plan: generic, but a string per telemetry, and it cannot use what a standard knows, such as a header
  shared by the whole document); three delegates (no place for a per-document cache).

## R9 - The Harvesting blob definition and identity

- **Found**: `Stem` and `Log` both carry `HarvestingCreationTime` (the header's `CreationDate`, in UTC),
  `MachineUserID` (the document's machine), `OperationalContractNumber` and `StemKey`. The first two are
  the same for every telemetry of a document.
- **Developer**: StanForD (Skogforsk) supports globally unique identifiers only in theory; a machine user id
  might be global within a contract; stem and log sequence keys from one machine are unique. Uniqueness
  beyond the name is the user's.
- **Decision**: `HarvestingBlobDefinition : BlobDefinition` in Forestry.ADX.StanForD. For each telemetry: a Stem or a
  Log (anything else → null); if its contract equals the previous telemetry's of that type, the previous
  partition; else a dictionary by contract per type; on a miss, one interpolation:
  `$"{folder}/year={t:yyyy}/month={t:MM}/day={t:dd}/contract={contract}"` with `t` the creation time in
  UTC, and the name prefix `$"{MachineUserID}-{t:yyyyMMdd'T'HHmmss'Z'}-"`. `GetBlobName` is `prefix + StemKey`; `GetSequence` is
  `StemKey`, for logs too (a log's stem key). A missing contract fails earlier, in Forestry.StanForD's own
  policies.
- **Decision** (developer, 2026-12-03): the naming, its reason and its limits are documented, in the README's
  "Blob names" section and the XML docs of `BlobPartition.GetBlobName` and `HarvestingBlobDefinition`:
  - **Machine user id**: whose telemetries they are.
  - **Creation time**: which document, to the second. The same document sent again gets the same name and is
    not stored twice; a later document gets its own, so its new stems are not lost.
  - **First stem key**: which collection of the document.
  - **Not safe against duplicates**: stems repeated in a later document are stored again (61% of the stems in
    the samples' documents were in an earlier one), and two organisations may use the same machine user id.
    A name cannot solve that; the manifest (R18) is for the repeated stems.
- **Decision: machine names in blob names** (developer, 2026-12-03). A person names the machine, so
  `MachineUserID` can hold characters a blob name cannot. In the blob's name only, letters lose their marks (`ö` → `o`,
  `å` and `ä` → `a`) and other characters become `-`: `Skördare 7/B` → `Skordare-7-B`. A fixed table, not Unicode
  normalization, which does nothing where .NET runs without language data (measured: invariant globalization), so one
  document would get two names. Decided before anything is stored, since changing it later changes names. Contract
  numbers are not changed but refused: they are what queries filter on.
- **Rationale**: FR-015, FR-018, FR-022, US4, US5.
- **Theory and practice** (developer, 2026-12-03): StanForD is a general exchange format; practice is
  narrower than what it allows. A Harvesting document's stems and logs normally reference one object
  definition, so one operational contract.
- **Measured** (2026-12-03, the 254 local masked Harvesting documents; masking keeps stem keys): 232 use one
  contract, 20 have no stems, 2 use two contracts (one switch partway). The blob definition is therefore
  built for one contract (the previous partition is checked first) and stays correct for several.
- **Decided: the creation time in names** (developer, 2026-12-03).
  Documents from one machine, day and contract can start with the
  same stem and hold more stems each time. With `{MachineUserID}-{StemKey}` the later ones were reported as
  already uploaded: 11 of 236 collections, 256 of 35,605 stems never stored. With the document's creation
  time in the name as well, 0 are lost and the 5 exact resends are still caught; stems stored more than once
  go from 5,521 to 6,060 (duplicates are an open problem either way, R16).
- **Stem keys are not in order** (2026-12-03). Keys ascend in only 62 of 236 collections, so first and
  last are not a range, and an overlap check cannot rely on them. `StemNumber` ascends in all 236 but is not
  unique per machine and contract.
- **StanForD's key rules** (developer, 2026-12-03, and the V4.1 schemas): the stem number restarts for every
  harvesting object. The stem key does not: it is unique for a `MachineKey`, reset only when that changes,
  and need not be sequential. A log key restarts for every stem. So machine and stem key identify a stem
  whatever the object or contract; the contract is a filter in the path, not part of the identity.
- **Measured** (same documents, 8 machines): 35,605 machine and stem key pairs, none in two contracts, one
  seen with differing data. Without the machine, stem keys collide between machines. `MachineKey` and
  `MachineUserID` are one to one here, so the samples cannot show which is safer.
- **Measured, overlap**: 55,583 of the 91,188 stems in the documents were already in an earlier document.
  262 document pairs overlap, 72 created the same day, the rest up to 11 days apart. Comparing first and
  last (or lowest and highest) keys reports 4,969 more pairs that do not overlap. The exact keys as packed
  intervals take 100 bytes per document (median), 2,092 at most.
- **Found, Azure**: a block has an ID (64 bytes) and no metadata; a blob has up to 8 KB of metadata, returned
  by List Blobs. Blob index tags need more than Storage Blob Data Contributor and are not searchable with
  hierarchical namespace.
- **Considered for the overlap check**, superseded by R18's manifest: store machine and packed stem keys in the blob's metadata;
  when a collection opens, list the machine's blobs for that contract over the previous days and leave out
  stems already stored. Before the commit is too late to drop single stems: they are already in blocks.
- **Open for spec 002: machine identifier** (proposed): `MachineUserID` in names, as StanForD advises; compare
  keys only when `MachineKey` matches too, or a reset key would drop new stems. `MachineKey` is not read by
  Forestry.StanForD today.

## R10 - Upload options, presets and defaults

- **Decision**: `UploadOptions` holds a function creating a kind of document's `DeserializeOptions` (R7), its `SerializeJsonLinesOptions`, a
  `Func<BlobDefinition>` (`CreateBlobDefinition`) creating a blob definition for every upload, `BlockSize` (default 4 MiB, uncompressed) and `TargetSize` (default 100 MiB, uncompressed).
  `AzureDataExplorerClientOptions.Uploads` holds upload options by name; a preset is named upload
  options a bridge adds.
- **Decision**: `UploadAsync(Stream | PipeReader document, UploadOptions options, CancellationToken)` in
  Forestry.ADX. The bridge adds `AddHarvesting(this AzureDataExplorerClientOptions, Action<UploadOptions>?)`
  (adds or adjusts the upload options named `Harvesting`) and `UploadHarvestingAsync(this AzureDataExplorerClient,
  Stream | PipeReader, CancellationToken)` (developer: an extension method), which uses the options'
  `Harvesting` upload options, or the default preset when none were added.
- **Decision**: the Harvesting preset: `() => new DeserializeXmlOptions().AddHarvesting()`,
  `new SerializeJsonLinesOptions().AddHarvesting()`, `() => new HarvestingBlobDefinition()` (R9).
- **Rationale**: FR-004, FR-021, FR-022; the user writes nothing but the client and the call.
- **Alternatives considered**: block size counted compressed (unknown until compressed; uncompressed is
  what the bounded writer counts).

## R11 - The result

- **Decision**: `UploadResult` lists the document's blobs and, per telemetry type, the telemetries the
  blob definition left out. A collection has its blob name, telemetry type, first, last, count, and the outcome `Committed`, `AlreadyUploaded` or `NotCommitted` (with the status and error code of the
  refusing call). `UploadAsync` returns `ClientResult.FromValue(upload, lastResponse)`.
- **Decision**: a failure while reading (deserialization, cancellation, an early stop, an observer's
  exception, a block that cannot be put after retries) throws, and nothing is committed. A commit that fails
  after its retries does **not** throw: the collection is `NotCommitted` in the result, and the other
  commits still run, so the caller learns what is committed and what not (FR-010). **Agreed** (developer,
  2026-12-02).
- **Decision: a document without telemetries** (developer, 2026-12-03): it sends no call, but a `ClientResult`
  cannot be created without a response, so its `ClientResult<UploadResult>` has an empty in-memory response (204).
  Alternative considered: returning `UploadResult` itself. 20 of the 254 sample documents have no stems.
- **Known limit**: when a commit succeeds but its response is lost, the retry finds the blob and reports
  `AlreadyUploaded`. The data is right; only the label is not.
- **Rationale**: FR-010, FR-017; once commits start, part of the document may be visible, so the result
  must say exactly what.
- **Alternatives considered**: throwing on the first failed commit (the caller would not know what was
  committed); an exception carrying the `UploadResult` (heavier, and still a partial success).

## R12 - Credentials out of sight

- **Decision**: the client writes no message containing a request's URL query or headers; errors name the
  blob, the call and the status only. A test runs failing uploads with a fake token and a container URL
  carrying a fake `sig`, and searches every exception message and `UploadResult` for both (S0, FR-005).

## R13 - Tests

- **Decision**: an in-memory Blob Storage handler (`FakeBlobStorage : HttpMessageHandler`) behind
  `HttpClientPipelineTransport`: it keeps uncommitted blocks per blob name and block ID, commits block
  lists, honours `If-None-Match: *`, records every request (method, URL, headers) and can be scripted to
  fail a call (503 once, 403 always). No network, no Azurite (A3).
- **Decision**: Forestry.ADX's tests use telemetry types of their own (`TestReading`), a small XML test
  document and a test blob definition (`TestBlobDefinition`, partitioning by day and contract, counting how often it is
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
  `DefaultAzureCredential` (pointing to the bridge); access (the role, R17); how an upload works (blocks, commit after the whole
  document, 7-day expiry); layout and the matching external table (`.create external table … partition by
  … pathformat = …`, `dataformat = multijson`, gzip); blob names, why, and their limits (R9); results and failures; options and
  upload options. Forestry.ADX.StanForD's README: the Harvesting preset, every value it sets. Every code
  example is a test (D0).

## R16 - Blob sizes for ADX (out of scope, recorded for what comes next)

- **Developer** (2026-12-03): ADX's external tables like files between 100 MB and 1 GB (citation still to
  be found; compressed or not to be checked). Appending blocks up to a limit, rather than finishing a blob
  with one document, is likely to come soon with getting the ADX settings right in Forestry.ADX.StanForD,
  with handling duplicates an open problem.
- **Found** (2026-12-03, the 246 local masked Harvesting documents and the Harvesting sample's JSON
  Lines): a stem is 939 bytes of JSON Lines and a log 1,488; gzip shrinks them about 22× and 25×. An
  average document (367 stems, 1,002 logs) gives a Stem blob of 0.35 MB (about 16 KB gzipped) and a Log
  blob of 1.5 MB (about 60 KB gzipped); the largest (6,024 stems, 16,659 logs) 5.7 MB and 25 MB (about
  0.26 MB and 1 MB gzipped). Blobs of this spec are 1,000 to 10,000 times below 100 MB.
- **How appending would work**: put the new blocks, then Put Block List with the committed IDs as
  `<Committed>` and the new as `<Latest>`, `If-Match: {ETag}` so two writers cannot both append; the name
  `{source}-{created}-{first}` stays, `last` and `count` in metadata are updated; concatenated gzip members stay one
  valid file; block IDs per upload (R4) stay unique; 50,000 blocks per blob is far above the appends
  needed.
- **What it depends on**:
  - **Duplicates (open)**: a resent document is caught today because its blob name exists (FR-016); once a
    blob holds several documents, a resend of a later one has a name of its own and would be appended
    again. The manifest (R18, spec 002) is the likely answer.
  - **Finding the blob to append to**: the manifest (R18) can say which.
  - **Partitions limit the size**: a day and contract partition rarely gets more than a few documents from
    a machine (Log about 1.5 MB per document), so day partitions do not reach 100 MB even appended;
    month partitions, or compaction later (Put Block From URL, or ADX), would.
- **Decision for this spec**: none; out of scope. Every blob holds one document's collection, and the README
  says blobs are small for now and what is planned.

## R17 - Authentication and authorization

- **The layers under one Put Block**:

  ```text
  credential (DefaultAzureCredential)      which identity? (az login locally, managed identity in Azure)
     |  GetToken(scope "https://storage.azure.com/.default")
     v
  Microsoft Entra ID issues a token        a signed JWT: who (oid), for what (aud = storage), until (exp)
     |  BearerTokenPolicy, per try: "Authorization: Bearer ..."
     v
  Blob Storage, authentication             genuine, for storage, not expired?      no -> 401
     v
  Blob Storage, authorization (RBAC)       may this identity write this container? no -> 403
     v
  Put Block runs
  ```

- **Worked example**: a developer runs the client after `az login`. `DefaultAzureCredential` tries its
  sources in turn (environment variables, workload identity, managed identity, then developer tools such as
  Visual Studio, the Azure CLI and Azure PowerShell); the Azure CLI answers with a token for the developer's
  user, cached and refreshed before its hour runs out. Blob Storage checks the token (authentication), then
  the role assignments on the account or container (authorization). Writing blobs needs a data role such as
  **Storage Blob Data Contributor**; subscription Owner or Contributor manage the account but cannot write
  blobs, and get `403 AuthorizationPermissionMismatch`.
- **What can be tested where**:
  - The scope asked for and the token on every try, refreshed on a retry: unit tests, fake token provider
    (T013).
  - What the client does when refused: unit tests, `FakeBlobStorage` scripted to answer
    `403 AuthorizationPermissionMismatch` or `401 InvalidAuthenticationInfo`. On a Put Block the upload
    throws at once (no retry: 401 and 403 are not retried by the pipeline), nothing is committed, and the
    message names the blob, the call, the status and the error code, for the 403 with the hint that the
    identity needs a role such as Storage Blob Data Contributor, and no token (T016, R11, R12). On Put Block List the
    collection is `NotCommitted` with that status and error code.
  - Real tokens and real RBAC: only against real Azure, by hand (T062). Azurite can check a token's shape
    but has no role assignments, and is excluded (A3).
- **The source chain and developers' machines**: the automated tests never run the chain. They use the fake
  token provider; the README tests only construct `DefaultAzureCredential`, which asks for nothing until
  its first `GetToken` (never called): construction reads a few environment variables at most, so
  `dotnet test` gets no token, starts no `az` process and makes no network call, whatever is installed. Only the manual check gets real
  tokens; it narrows the chain to the one source the developer has with the `AZURE_TOKEN_CREDENTIALS`
  environment variable, set in that shell only (e.g. `AzureCliCredential`, or `VisualStudioCredential`
  for a developer without the Azure CLI; `dev` for the developer tools only). The code stays
  `new DefaultAzureCredential()`; these values are valid in Azure.Identity 1.21.0 (T002).
- **Decision**: no change to the API; the README gets an "Access" section (the role, and that Owner or
  Contributor is not enough; T059); the error hint above; the manual check uploads with and without the
  role (T062). **Agreed** (developer, 2026-12-03).
- **Alternatives considered**: a credential chosen in code for the manual check (`AzureCliCredential`;
  every developer without the Azure CLI would edit code); Azurite (no RBAC, A3); an automated test against
  real Azure (needs secrets in CI and a storage account; later, if at all).

## R18 - A manifest with a lease (out of scope, for spec 002)

- **Developer** (2026-12-03): a manifest on the side; an upload acquires a lease on it before writing, reads
  it, and decides what may be written. When the lease is taken, deserialization is delayed up to a point.
  Leasing and throttling are common parts of Forestry.ADX.
- **Scope**: one manifest per machine (`MachineUserID` in its name, stem keys per `MachineKey` inside), as
  stem keys are unique per machine whatever the contract (R9). Uploads of different machines never wait for
  each other. Kept outside `stem/` and `log/`, so ADX's external tables do not read it.
- **Flow**: the first telemetry gives the machine; acquire the lease and read the manifest; leave out stems
  already stored; put blocks; write the new blobs as pending in the manifest; commit the block lists; mark
  them committed; release the lease.
- **A crash between the commits and the manifest**: the next upload finds pending entries and checks whether
  those blobs exist. Stems are never marked stored before their blob is.
- **Waiting**: the observer awaits the lease in `OnNextAsync`, which pauses the deserialization; after a
  maximum wait the upload fails with nothing committed (the caller's stream stays open while waiting).
- **Leases**: 15 to 60 seconds, so renewed during an upload; a lost lease stops the upload before its commit.
- **Compared with keys in blob metadata (R9)**: one read instead of listing a folder per day, no 8 KB limit,
  and two simultaneous uploads cannot both store the same stem. It can also say which blob to append to (R16).
- **Who owns what**: Forestry.ADX the manifest, lease and waiting; the bridge, through its blob definition,
  which manifest a telemetry belongs to and its key. Azure's own throttling (503) is already retried by
  Forestry.Core's pipeline.
