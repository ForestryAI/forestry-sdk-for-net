---

description: "Task list for collections of telemetries to Blob Storage for ADX (ADX spec 001)"
---

# Tasks: Collections of telemetries to Blob Storage for ADX

**Input**: Design documents from `specs/001-blob-collections/` (plan.md, spec.md, research.md R1-R18,
data-model.md, contracts/public-api.md, quickstart.md) and `.specify/memory/constitution.md` 1.1.0.

**Prerequisites**: the plan agreed by the developer (2026-12-02, e496e3e), R3, R7 and R11 included.

**Board**: none for now (developer, 2026-12-02: spec drafted without a board issue). Review gates are
held in the conversation and recorded here.

**Tests**: Required (constitution C5). In every story phase: test shells first, one per acceptance
scenario, contract row or edge case; then a **test review gate** (the developer reviews the shells before
any code); then implementation. A story's shells may not compile until its implementation declares the
surface they call (accepted in the other silos).

- **Where tests live** (plan): Forestry.ADX's `test/UploadTests.cs`, `CredentialTests.cs`,
  `BlobDefinitionTests.cs`, `BlockTests.cs`, `IdentityTests.cs`, `PerformanceTests.cs`, `ReadmeTests.cs`;
  Forestry.ADX.StanForD's `test/HarvestingUploadTests.cs`, `PerformanceTests.cs`, `ReadmeTests.cs`; shared
  helpers in each `test/Fixtures/`. The file a task names is where its tests go.
- **Every test** uses `// Arrange`, `// Act`, `// Assert` comments (A3) and checks one behaviour.
- **No network** (A3): Blob Storage is `Fixtures/FakeBlobStorage.cs` behind System.ClientModel's
  `HttpClientPipelineTransport` (R13); tokens come from `Fixtures/FakeTokenProvider.cs`.
- **Masked samples only** (A4): the bridge's tests read `samples/stanford/documents`; Forestry.ADX's tests
  use telemetry types and documents of their own.
- **Every commit builds** except between a story's shells and its implementation.

**Organization**: Phases by user story in priority order: US1, US2, US5 (P1), then US3, US4 (P2), then
US6 (P3). US2 builds on US1's observer; US5 needs US1 and US2 (the bridge implements the blob definition); US3 and
US4 refine US1's blocks and commits; US6 documents everything.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: The user story the task belongs to (US1-US6)
- Paths are relative to `sdk/azure/` unless they start at the repository root (`.github/`, `eng/`,
  `README.md`, `samples/`)

## Not in this slice

- Calling ADX; SAS or shared key credentials; the manifest leaving out telemetries already stored (#191, R18); several documents per
  call; Parquet; diagnostics; releasing either package.
- Forwarding and Quality presets (once Forestry.StanForD reads them).

---

## Phase 0: Confirmation and setup

- [x] T001 Developer confirms research R1-R15 (C6); any change goes into research.md, data-model.md and the contract first (2026-12-02: the plan agreed, R3, R7 and R11 as drafted; e496e3e)
- [x] T002 [P] Package versions (R1, R14): `Azure.Identity` at its latest stable `1.x`, test-only, in `eng/packaging/Directory.Support.Packages.props` (beside the other test-only versions); check that the Azure.Core it brings is 1.48.0 or later (R2) (2026-12-03: Azure.Identity 1.21.0, bringing Azure.Core 1.53.0; the `AZURE_TOKEN_CREDENTIALS` values of R17 are valid)
- [x] T003 [P] The bridge project (R14): `Forestry.ADX.StanForD/` with `Directory.Build.props` (`IsShippingLibrary`, as Forestry.ADX's), `Forestry.ADX.StanForD.slnx`, `CHANGELOG.md` (`1.0.0-beta.1 (Unreleased)`), `README.md` (goals only until T057), `src/Forestry.ADX.StanForD.csproj` (`1.0.0-beta.1`; project references to `../../Forestry.ADX/src/Forestry.ADX.csproj` and `../../../stanford/Forestry.StanForD/src/Forestry.StanForD.csproj`, nothing else, A1; `InternalsVisibleTo` its tests), `test/Forestry.ADX.StanForD.Tests.csproj` and `.runsettings` (`Category!=Performance`) as Forestry.ADX's; builds empty (2026-12-03: builds, 0 warnings)
- [x] T004 [P] CI and the SDK README (R14): `.github/workflows/ci.yml` gets `build-test (Forestry.ADX.StanForD)`; the root `README.md` package table gets a Forestry.ADX.StanForD row (Planned) beside Forestry.ADX's (2026-12-03: done)
- [x] T005 [P] Forestry.ADX test project (R13): a test-only project reference to `../../../serialization/Forestry.Serialization.Xml/src/Forestry.Serialization.Xml.csproj` (to read test documents) and a `PackageReference` to `Azure.Identity`; the README and `ReadmeTests.cs` copied to `Readme/` in the output, as Forestry.Core's test project does (2026-12-03: `ReadmeTests.cs` is copied once it exists (T057))
- [x] T006 [P] `test/Fixtures/FakeBlobStorage.cs` in Forestry.ADX (R13): an `HttpMessageHandler` keeping uncommitted blocks per blob name and block ID and committed blobs (bytes, content type, metadata); Put Block → 201; Put Block List → 201, or 409 `BlobAlreadyExists` when `If-None-Match: *` and the blob exists; anything else → 400; it records every request (method, URI, headers, body length) and can be scripted to fail chosen calls (e.g. 503 once, 403 always) by call kind and blob; `CreateOptions()` returning `AzureDataExplorerClientOptions` whose `Transport` is the handler's; a helper reading a committed blob back as JSON Lines lines (decompressing concatenated gzip members) (2026-12-03: done)
- [x] T007 [P] `test/Fixtures/FakeTokenProvider.cs`, `TestReading.cs`, `TestDocuments.cs` in Forestry.ADX (R13): an `AuthenticationTokenProvider` returning `secret-token-123` and counting calls (or throwing, when told); `TestReading : Telemetry` (`Source`, `Created` (the document's creation time), `Sequence`, `Contract`, `Day` as `DateOnly`, `Value`) with deserialize options reading it from a small XML document; `TestDocuments` building documents of N readings over given contracts and days, as a `Stream` and as a `PipeReader` (2026-12-03: done, with `CallbackObserver.cs` for a caller's own observer)
- [x] T008 [P] `test/Fixtures/TestBlobDefinition.cs` in Forestry.ADX (R8, R13): `TestBlobDefinition : BlobDefinition` partitioning `TestReading` by `day=…/contract=…` under `reading/`, naming `{Source}-{Created}-{Sequence}`, sequence `Sequence`, leaving other types out; caching partitions per (day, contract); counting `GetPartition`, `Path` and `GetBlobName` calls; able to return a path or name with a chosen bad character (written once T018 declares `BlobDefinition`) (2026-12-03: done)
- [x] T009 [P] `test/Fixtures/MaskedSamples.cs` in Forestry.ADX.StanForD (A4): the paths of the masked Harvesting documents in `samples/stanford/documents` (plain XML only), found from the repository root; `FakeBlobStorage.cs` and `FakeTokenProvider.cs` linked from Forestry.ADX's test project (`<Compile Include=… Link=…>`), not copied (2026-12-03: done; compiles once T019 declares the client options)

---

## Phase 1: User Story 1 - Create the client and upload a document (Priority: P1) 🎯 MVP

**Goal**: `AzureDataExplorerClient` with a bearer token per try through Forestry.Core's pipeline;
`UploadAsync` from a `Stream` or `PipeReader` with `UploadOptions`; the observer given to the
deserialization through a factory (R7); one collection per partition, blocks put as gzip members while reading,
block lists committed only after the document completes (R2-R7, R10, R11).

**Independent Test**: With `FakeBlobStorage`, upload a test document and check blocks were put while
reading, block lists committed only after, each blob holding one partition's readings, and a bearer token
on every request (quickstart, automated).

### Test shells for User Story 1 ⚠️

- [x] T010 [P] [US1] Upload in `test/UploadTests.cs` (US1-1, SC-002): 10 readings of one contract and day → one committed blob; its lines are the 10 readings in order; `UploadResult.Blobs` has one `Committed` entry with blob name, type, first, last and count 10 (2026-12-03: two tests: the blob, the result)
- [x] T011 [P] [US1] Stream and PipeReader in `test/UploadTests.cs` (US1-2): the same document as a `Stream` and as a `PipeReader`, each to its own `FakeBlobStorage` → the same blob names and bytes after decompression (2026-12-03: done)
- [x] T012 [P] [US1] Blocks before commit in `test/UploadTests.cs` (US1-3, FR-009): with a block size of 1 KiB and a document of several KiB, the recorded requests have Put Block calls before the first reading's deserialization ends (an observer the test adds after the client's records the order) and every Put Block List after the last Put Block (2026-12-03: three tests, one for a blob of several blocks committed once, after its final block)
- [x] T013 [P] [US1] Token in `test/CredentialTests.cs` (US1-4, R2, R17): the token provider is asked for the scope `https://storage.azure.com/.default`; every recorded request has `Authorization: Bearer secret-token-123`; with a scripted 503 once on a Put Block, the token provider is asked again on the retry (per try) (2026-12-03: three tests)
- [x] T014 [P] [US1] Retries in `test/UploadTests.cs` (US1-5): a scripted 503 once on a Put Block and once on a Put Block List → the upload completes, the blob is committed once (2026-12-03: a theory over both calls)
- [x] T015 [P] [US1] Failures while reading in `test/UploadTests.cs` (US1-6, US1-7, FR-009): a document failing to deserialize after several blocks → the deserialization's exception, no Put Block List recorded, `FakeBlobStorage` holds no committed blob; the token cancelled mid-document → `OperationCanceledException`, nothing committed (2026-12-03: two tests)
- [x] T016 [P] [US1] Refusals and credentials out of sight in `test/CredentialTests.cs` (US1-8, S0, FR-005, R12, R17): a Put Block answered `403 AuthorizationPermissionMismatch`, and another `401 InvalidAuthenticationInfo` → the upload throws after one try (no retry), nothing committed, the message names the blob, the call, the status and the error code, and for the 403 hints that the identity needs a role such as Storage Blob Data Contributor; a Put Block List answered 403 → that collection `NotCommitted` with status 403 and the error code; a container URI with `?sig=secret-sig-456`; failing uploads (403 always on Put Block; a failed deserialization; a token provider that throws) → no exception's `ToString()` and no `UploadResult` value contains `secret-token-123` or `secret-sig-456` (2026-12-03: six tests; the refusal is a `ClientResultException`; only the 403 hints at the role, since a 401 is not about roles)
- [x] T017 [P] [US1] Edge cases in `test/UploadTests.cs`: an empty document → no request, an empty `UploadResult`; the caller's own observer factory in the same deserialize options also hears every reading; the same `UploadOptions` used for two uploads one after another → two blob definitions created (`CreateBlobDefinition` called twice); `UploadAsync` with null arguments → `ArgumentNullException` (2026-12-03: four tests; the empty document's result has an empty 204 response (R11))

### Review gate

- [x] T018 [US1] **Test review gate**: the developer reviews T006-T017 before T019 (C5) (2026-12-03: passed)

### Implementation for User Story 1

- [x] T019 [P] [US1] Public surface in `src/UploadOptions.cs`, `src/AzureDataExplorerClientOptions.cs`, `src/BlobDefinition.cs`, `src/UploadResult.cs` (contract): `UploadOptions` (constructor, `CreateBlobDefinition`, `BlockSize` 4 MiB, `TargetSize` 100 MiB, validation `0 < BlockSize ≤ TargetSize`); `AzureDataExplorerClientOptions : ClientPipelineOptions` with `Uploads`; `BlobDefinition`, `BlobPartition`; `UploadResult`, `UploadedBlob`, `UploadResponseType`; XML docs on every member, `GetBlobName`'s saying a name must tell documents apart, why, and that it is not safe against duplicates on its own (R9) (2026-12-03: done; `BlockSize ≤ TargetSize` is checked when an upload starts, so the two can be set in any order)
- [x] T020 [P] [US1] `src/TelemetryBlockOperations.cs` (R3, R4): Put Block and Put Block List messages through the pipeline, `x-ms-version: 2025-01-05`; block IDs as base64 of `{upload guid:N}{index:D6}`; the block list XML; `If-None-Match: *`, `x-ms-blob-content-type: application/x-ndjson`, `x-ms-meta-first`, `-last`, `-count`; 201 → committed, 409/412 → already uploaded, other → not committed with status and error code (`x-ms-error-code`); errors name the blob and call only (R12) (2026-12-03: done)
- [x] T021 [US1] `src/TelemetryBlob.cs` (R5, R6): a `BoundedTelemetryStream` (target size) over a reusable buffer; after each telemetry, when the buffer reaches the block size, compress it as one gzip member (`CompressionLevel.Fastest`) and put it; `CloseAsync` puts the last block; first, last, count; blob name `{Path}/{name}.jsonl.gz` (2026-12-03: done; the observer compresses and puts, with one compression buffer per upload)
- [x] T022 [US1] `src/TelemetryObserver.cs` (R6, R7): `IAsyncObserver<Telemetry>`; `OnNextAsync` asks the blob definition for the partition, finds the collection by partition instance (the last one first), opens one with the name from `GetBlobName(first)`; `OnCompletedAsync` closes all, commits in opening order, records outcomes; `OnErrorAsync` drops all buffers (2026-12-03: done; commits run after the deserialization has ended, not in `OnCompletedAsync` (R6))
- [x] T023 [US1] `src/AzureDataExplorerClient.cs` (R2, R7, R11): constructor validating arguments, `ForestryClientPipeline.Create` with `BearerTokenPolicy(credential, "https://storage.azure.com/.default")` per try; the observer factory added once per `UploadOptions` (on first use) returning the `AsyncLocal` upload or null; `UploadAsync` overloads enumerating `TelemetrySerialization.DeserializeAsync` to the end and returning `ClientResult.FromValue(upload, lastResponse)`, with an empty in-memory 204 response when nothing was sent (R11) (2026-12-03: done; later the same day each upload got deserialize options to itself instead of the `AsyncLocal` (R7), with 3 more tests in `test/UploadTests.cs`)
- [x] T024 [US1] Run `dotnet test Forestry.ADX/Forestry.ADX.slnx`: T010-T017 pass, 0 build warnings (D0) (2026-12-03: 27 tests pass, 0 warnings)

**Checkpoint**: a document reaches Blob Storage as committed blobs, only once it has been read completely.

---

## Phase 2: User Story 2 - Partitions and a layout ADX can declare (Priority: P1)

**Goal**: the blob definition abstraction used to the full: one collection per partition instance, paths and names
asked for once, telemetries left out counted, characters checked (R8).

**Independent Test**: with `TestBlobDefinition`, a document over two days and two contracts gives one blob per
day and contract, each under its path; the blob definition's call counts show one path per partition and one name
per collection.

### Test shells for User Story 2 ⚠️

- [x] T025 [P] [US2] Partitions in `test/BlobDefinitionTests.cs` (US2-1): readings of contracts A and B on one day, interleaved → two blobs, `reading/day=…/contract=A/…` and `…/contract=B/…`, each with only its contract's readings (2026-12-03: written; passes already)
- [x] T026 [P] [US2] Asked once in `test/BlobDefinitionTests.cs` (US2-2, FR-013): 1,000 readings over 2 partitions → `Path` read twice, `GetBlobName` called twice, `GetPartition` 1,000 times (2026-12-03: written; passes with one blob per partition, fails with several: the path is asked for per blob)
- [x] T027 [P] [US2] Left out in `test/BlobDefinitionTests.cs` (US2-3): a document with readings and another telemetry type the blob definition leaves out → no blob for the other type; `UploadResult.LeftOut[otherType]` equals its count (2026-12-03: written; passes already)
- [x] T028 [P] [US2] Characters in `test/BlobDefinitionTests.cs` (US2-4, FR-014): theory over a space, `å`, `?`, `\`, `#` in a path and in a name → `InvalidOperationException` naming the type, the path or name and the character, before any Put Block List; empty path, empty name, a path starting or ending with `/`, a folder that is empty, `.` or `..` (it would leave the container) → the same; two collections of one upload with the same blob name (their blocks would mix) → `InvalidOperationException` naming the blob, nothing committed (2026-12-03: written; fails until T031)
- [x] T029 [P] [US2] A blob definition per upload in `test/BlobDefinitionTests.cs` (US2-5): two uploads with the same `UploadOptions` → two `TestBlobDefinition` instances; the second's caches start empty (2026-12-03: written; passes already)

### Review gate

- [x] T030 [US2] **Test review gate**: the developer reviews T025-T029 before T031 (C5) (2026-12-03: passed)

### Implementation for User Story 2

- [x] T031 [US2] `src/BlobNames.cs` and the observer (R8, FR-012 to FR-014): the allowed characters and the folders checked once per path and once per name; a path asked for once per partition, also when it gets several blobs; a blob name used twice in one upload refused; full names; left-out counts per type in `UploadResult` (2026-12-03: done)
- [x] T032 [US2] Run `dotnet test Forestry.ADX/Forestry.ADX.slnx`: T010-T029 pass, 0 build warnings (2026-12-03: 57 tests pass, 0 warnings)

**Checkpoint**: any blob definition a bridge writes decides where telemetries go, at the cost it chooses.

---

## Phase 3: User Story 5 - Harvesting in one call (Priority: P1)

**Goal**: Forestry.ADX.StanForD's `HarvestingBlobDefinition`, the Harvesting preset, `AddHarvesting()` and
`UploadHarvestingAsync` (R9, R10).

**Independent Test**: with `FakeBlobStorage`, `UploadHarvestingAsync` uploads a masked Harvesting
document with nothing else set; Stem and Log blobs under the expected paths and names (quickstart).

### Test shells for User Story 5 ⚠️

- [x] T033 [P] [US5] Harvesting in `Forestry.ADX.StanForD/test/HarvestingUploadTests.cs` (US5-1, FR-021, FR-022): a masked Harvesting document from a `Stream` with default options → Stem blobs under `stem/year=…/month=…/day=…/contract=…/` and Log blobs under `log/…`, named `{MachineUserID}-{created}-{first StemKey}.jsonl.gz` (created: `CreationDate` in UTC as `yyyyMMddTHHmmssZ`), metadata first and last stem keys; the date is the document's `CreationDate` in UTC; every stem and log of the document is in one blob (compared with deserializing the document directly) (2026-12-03: written, over every committed sample)
- [x] T034 [P] [US5] PipeReader in `HarvestingUploadTests.cs` (US5-2): the same document as a `PipeReader` → the same blobs (2026-12-03: written)
- [x] T035 [P] [US5] Adjusting in `HarvestingUploadTests.cs` (US5-3): `AddHarvesting(o => o.TargetSize = …)` → the adjusted size used (several blobs per partition), the blob definition and options otherwise the preset's; without `AddHarvesting` the default preset is used (2026-12-03: written, and an upload starting in the middle of another (R7))
- [x] T036 [P] [US5] Cached paths in `HarvestingUploadTests.cs` (R9): `HarvestingBlobDefinition` over a document of one contract returns the same partition instance for every stem and builds the path once (an internal counter visible to the tests); over two contracts, twice; a header or other telemetry → null (2026-12-03: written; the path is checked to be the same string instead of counting; for the gate: characters a blob name cannot hold become `-` in the machine part of the name)
- [x] T037 [P] [US5] References in `HarvestingUploadTests.cs` (US5-4, FR-023, A1): the bridge assembly's referenced assemblies are Forestry.ADX's, Forestry.StanForD's and what they bring, nothing else (2026-12-03: written)

### Review gate

- [x] T038 [US5] **Test review gate**: the developer reviews T033-T037 before T039 (C5) (2026-12-03: passed; machine names keep their letters, other characters become `-`)

### Implementation for User Story 5

- [x] T039 [US5] `Forestry.ADX.StanForD/src/HarvestingBlobDefinition.cs` (R9): Stem and Log; the previous partition per type when the contract matches; else a dictionary by contract; one interpolation per miss from `HarvestingCreationTime` (UTC) and the contract; names `{MachineUserID}-{created}-{StemKey}`, the part before the stem key built once per partition; XML docs say what each part of the name is for and that the name alone is not safe against duplicates (R9); sequence `StemKey` (2026-12-03: done)
- [x] T040 [US5] `Forestry.ADX.StanForD/src/HarvestingUpload.cs` (R10, contract): `Name`, `CreateOptions()`, `AddHarvesting`, both `UploadHarvestingAsync` overloads (extension methods); XML docs (2026-12-03: done)
- [x] T041 [US5] Run `dotnet test Forestry.ADX.StanForD/Forestry.ADX.StanForD.slnx`: T033-T037 pass, 0 build warnings (2026-12-03: 25 tests pass, 0 warnings)

**Checkpoint**: a user uploads Harvesting documents with the client and one call.

---

## Phase 4: User Story 3 - Large documents with bounded memory (Priority: P2)

**Goal**: blocks at the block size, collections closed at the target size and committed only with their
document, memory bounded (R5, R6, C3).

**Independent Test**: a small block and target size; several blobs per partition, several blocks each,
all telemetries once; performance tests show peak memory flat against 10× input.

### Test shells for User Story 3 ⚠️

- [x] T042 [P] [US3] Blocks in `test/BlockTests.cs` (US3-1, FR-007): block size 1 KiB → Put Block bodies decompress to about 1 KiB each (the last smaller); every committed blob decompresses, as one stream of concatenated gzip members, to its JSON Lines (2026-12-03: written; passes already)
- [x] T043 [P] [US3] Target size in `test/BlockTests.cs` (US3-2, FR-008): target size 4 KiB, one partition → several blobs, each named from its own first reading, none above the target by more than one reading; all committed after the document; together all readings once (2026-12-03: written; passes already)
- [x] T044 [P] [US3] Failure after a size close in `test/BlockTests.cs` (US3-3): a document failing after its first collection closed on size → no Put Block List at all (2026-12-03: written; passes already)
- [x] T045 [P] [US3] Memory in `test/PerformanceTests.cs` of both packages (US3-4, C3, SC-006; trait `Category=Performance`): peak managed memory uploading N and 10×N readings (Forestry.ADX) and 1 and 10 concatenated masked documents' worth of stems (bridge) differs by less than one block size (2026-12-03: written; passes already, run with `-s Performance.runsettings`; both packages added to the performance jobs in `ci.yml`)

### Review gate

- [x] T046 [US3] **Test review gate**: the developer reviews T042-T045 before T047 (C5) (2026-12-03: passed)

### Implementation for User Story 3

- [x] T047 [US3] What T042-T045 show missing in `src/` (closing on `IsFull`, buffer reuse, the compressed copy released after each put) (2026-12-03: nothing missing: US1 built it)
- [x] T048 [US3] Run both solutions, and `--filter Category=Performance` on both test projects: all pass (2026-12-03: 62 and 25 tests pass, and the memory test of each package; 0 warnings)

**Checkpoint**: memory is bounded by block size × open collections.

---

## Phase 5: User Story 4 - Names that identify a collection (Priority: P2)

**Goal**: `{source}-{created}-{first}` names with the first and last in metadata; a resent document reported as already
uploaded; commit failures as outcomes (R3, R9, R11).

**Independent Test**: upload a document twice; the second reports every collection `AlreadyUploaded`,
the first's blobs unchanged.

### Test shells for User Story 4 ⚠️

- [x] T049 [P] [US4] Names and metadata in `test/IdentityTests.cs` (US4-1, FR-015): a committed blob's name ends `{source}-{created}-{first}.jsonl.gz`; its metadata `first`, `last`, `count` match its readings; content type `application/x-ndjson`; no content encoding (R3) (2026-12-03: written; passes already)
- [x] T050 [P] [US4] Resent in `test/IdentityTests.cs` (US4-2, FR-016, SC-005): the same document twice → the second's collections `AlreadyUploaded`, the blobs' bytes and metadata unchanged (2026-12-03: written; passes already)
- [x] T051 [P] [US4] Nothing lost in `test/IdentityTests.cs` (US4-3): a later document (another creation time) starting at the same first sequence with more readings → `Committed` under its own name, the first blob unchanged, every reading of both documents stored (2026-12-03: written; passes already)
- [x] T052 [P] [US4] At the same time in `test/IdentityTests.cs` (edge case, R4): two uploads of the same document started together → one set `Committed`, the other `AlreadyUploaded`; the committed blob decompresses to exactly one copy of the readings (block IDs did not mix) (2026-12-03: written; passes already)
- [x] T053 [P] [US4] Commit failing part way in `test/IdentityTests.cs` (FR-010, R11): two partitions, the second's Put Block List scripted 403 → no exception; the first `Committed`, the second `NotCommitted` with status 403 and its error code (2026-12-03: written; a 409 for another reason than an existing blob, e.g. `ContainerBeingDeleted`, fails until T055: it is reported as already uploaded)

### Review gate

- [x] T054 [US4] **Test review gate**: the developer reviews T049-T053 before T055 (C5) (2026-12-03: passed)

### Implementation for User Story 4

- [x] T055 [US4] What T049-T053 show missing in `src/TelemetryBlockOperations.cs` and the observer (2026-12-03: done: only a 409 `BlobAlreadyExists`, or a 412, means already uploaded)
- [x] T056 [US4] Run `dotnet test Forestry.ADX/Forestry.ADX.slnx`: all pass (2026-12-03: 72 and 25 tests pass, 0 warnings)

**Checkpoint**: resent documents cannot duplicate or overwrite blobs; every collection's outcome is known.

---

## Phase 6: User Story 6 - The README and the samples show the way (Priority: P3)

**Goal**: both READMEs per R15, every example a test (D0); CHANGELOGs and the SDK README updated.

### Test shells for User Story 6 ⚠️

- [x] T057 [P] [US6] README examples in `test/ReadmeTests.cs` of both packages (R15, FR-018), each between `// README:` and `// END README` against `FakeBlobStorage`: (1) quick start: `AddHarvesting()`, the client with `new DefaultAzureCredential()` (constructed, never asked for a token), `UploadHarvestingAsync` from a `FileStream`, the outcomes printed; (2) adjusting the preset; (3) `UploadAsync` with own `UploadOptions` and a blob definition; (4) reading the result's outcomes; a test per package checking every region appears verbatim in its README (copied to `Readme/`) (2026-12-03: written; the quick start is tested in the bridge and shown in both READMEs; the two word-for-word checks fail until T059; outlines in `readme-outlines.md`)
- [x] T058 [US6] **Test review gate**: the developer reviews T057 and the README outlines (sections per R15: quick start, access (R17), how an upload works, layout and the external table, blob names and their limits, results and failures, options; the bridge: the Harvesting preset and every value it sets) before T059 (C5) (2026-12-03: passed)

### Implementation for User Story 6

- [x] T059 [US6] `Forestry.ADX/README.md` and `Forestry.ADX.StanForD/README.md` written to the outlines, with the external table example (`.create external table … partition by … pathformat = …`, `dataformat = json`), an "Access" section (R17: writing needs a data role such as Storage Blob Data Contributor, subscription Owner or Contributor is not enough, a 403 `AuthorizationPermissionMismatch` means the role is missing), and a "Blob names" section (R9: each part of the name and why, and why the name alone is not safe against duplicates, hence the manifest; StanForD's ids globally unique only in theory; a machine user id might be unique within a contract; stem keys unique per machine, log keys per stem; an exact resend is reported as already uploaded, while telemetries repeated in a later document are stored again until the manifest), and a "Planned" section (R16): blobs are small for now (one document's collection each, typically tens of KB gzipped, far below the 100 MB-1 GB ADX's external tables prefer); appending blocks to committed blobs up to a limit is planned with the ADX settings in Forestry.ADX.StanForD, and leaving out repeated telemetries with a manifest (#191, R18) (2026-12-03: done; the external table uses `impersonate` and has `stem/` in its path format, to be run in T062)
- [x] T060 [P] [US6] CHANGELOGs: `1.0.0-beta.1 (Unreleased)` Features Added in both; the SDK `README.md`: Forestry.ADX and Forestry.ADX.StanForD rows (In development), "Where the POC stands" updated (2026-12-03: done)
- [x] T061 [US6] Run both solutions: everything passes, README tests included, 0 warnings (2026-12-03: 75 and 29 tests pass, 0 warnings)

---

## Phase 7: Polish & Cross-Cutting Concerns

- [x] T062 Validate `quickstart.md`: the automated part locally; the manual part (SC-003: an external table over a test container reads the blobs, partitions prune, a resend is `AlreadyUploaded`; R17: an identity without Storage Blob Data Contributor gets the 403 with a readable message and nothing committed) by the developer against a real ADX cluster, with `AZURE_TOKEN_CREDENTIALS` set in that shell to the one source the developer has; tick `checklists/requirements.md`; spec status Implemented (2026-12-03: the automated part passes, performance tests included; checklist ticked; spec status set; the manual part is still to be done, with `samples/stanford/upload`) (2026-12-07: the manual part done on a Dev cluster in Sweden Central, `Dev(No SLA)_Standard_D11_v2`, the only Dev SKU there, deleted the same day: `Harvesting.kql`'s four commands accepted as written; 20 documents of 03687424 give 54,684 stems, 6,024 unique, 164,800 logs, 16,659 unique, as in the quickstart, so the `.jsonl.gz` blobs are read in full without a content encoding; `UniqueStems() | where Contract == "03700739" | count` gives 108 and downloads 1 blob; a resend is `AlreadyUploaded` with the blob's ETag unchanged; without Storage Blob Data Contributor, Owner only, the upload throws `403 AuthorizationPermissionMismatch` with the role hint and no blob, committed or uncommitted, is left)
- [x] T063 Pull request to `main` (the developer merges); delete `adx-setup` after the merge (2026-12-03: merged via #187, branch deleted; 2026-12-07: T062's result through `adx-001-real-cluster`)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Phase 0**: T002 before T005; T003 before T009; T006-T009 before the shells that use them (T008 compiles
  once T019 declares `BlobDefinition`).
- **US1 (Phase 1)**: first.
- **US2 (Phase 2)**: after US1 (the observer).
- **US5 (Phase 3)**: after US1 and US2 (the bridge implements the blob definition the client uses).
- **US3, US4 (Phases 4, 5)**: after US1; independent of each other and of US5.
- **US6 (Phase 6)**: after the others (it documents them).
- **Polish**: last.

### Within Each Story

Shells → review gate → implementation → test run. In US1: T019 first (the surface), T020 and T021 before
T022, T023 last.

### Parallel Opportunities

- Phase 0: T002-T009 mostly in parallel (see dependencies above).
- Shells in each story are all [P] (independent tests, by file).
- US3 and US4 can be worked side by side after US1 (different test files; T047 and T055 touch different
  source files).

## Implementation Strategy

### MVP First

US1 alone uploads a document to Blob Storage, committed only once read completely, with a test blob definition.
US1 + US2 + US5 is what a user needs: `UploadHarvestingAsync`.

### Incremental Delivery

US1 → US2 → US5 (usable) → US3 (production sizes) → US4 (resends) → US6 (README) → polish and PR. Each
story ends green, with its gate closed by the developer.

## Notes

- `tasks.md` is the truth (G0).
- Design changes found while implementing go back to research.md and the spec first (C6, G0).
- If a real ADX external table does not read `.jsonl.gz` blobs without a content encoding (T062), R3 is
  amended before the spec is Implemented. (2026-12-07: they are read; R3 stands.)
