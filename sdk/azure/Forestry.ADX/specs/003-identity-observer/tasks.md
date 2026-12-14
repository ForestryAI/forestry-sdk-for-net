---

description: "Task list for each stem stored once: the identity observer and its manifest (ADX spec 003)"
---

# Tasks: Each stem stored once

**Input**: Design documents from `specs/003-identity-observer/` (plan.md, spec.md, research.md R1-R15,
data-model.md, contracts/public-api.md, quickstart.md); `.specify/memory/constitution.md` 1.2.2; Forestry.StanForD's
constitution 3.0.0 (C1 amended 2026-12-13, #191).

**Prerequisites**: the plan agreed by the developer (2026-12-11 to 2026-12-13): the butt log decides and nothing is
held (R2); one `UseIdentification` setting sets the metrics' `Id` and the upload's rule (R15); `IdentityReaction`
`Fail`, `Ignore`, `Set` (R10, R14); `UploadResult.LeftOut` already renamed `Ignored` (3a3ea84).

**Board**: #191 (feature), with story issues #209 (setup), #210 (US1), #211 (US2), #212 (US5), #213 (US3), #214 (US4)
and #215 (US6), posted 2026-12-13. Each story issue's Architecture carries its scope and decisions, and its checklist
mirrors the story's tasks here.

**Tests**: Required (constitution C5). In every story phase: test shells first, one per acceptance scenario, contract
row or edge case; then a **test review gate** (the developer reviews the shells before any code); then
implementation. A story's shells may not compile until its implementation declares the surface they call.

- **Where tests live** (plan): Forestry.ADX's `test/ManifestTests.cs`, `LeaseTests.cs`, `ManifestFailureTests.cs`,
  `PerformanceTests.cs`, `ReadmeTests.cs`; Forestry.ADX.StanForD's `test/IdentificationTests.cs`, `KustoTests.cs`,
  `ReadmeTests.cs`; Forestry.StanForD.Harvesting's `test/StemMetricTests.cs`, `IdentificationTests.cs`,
  `PublicSurfaceTests.cs`; shared helpers in each `test/Fixtures/`. The existing `IdentityTests.cs` (spec 001's blob
  names) keeps its name and content.
- **Every test** uses `// Arrange`, `// Act`, `// Assert` comments (A3) and checks one behaviour.
- **No network, no sleeps** (A3, R13): Blob Storage is `Fixtures/FakeBlobStorage.cs`; waits and renewals run on a
  `FakeTimeProvider`.
- **Masked samples only** (A4): the bridge's tests read `samples/stanford/documents`; Forestry.ADX's tests use test
  telemetries of their own.
- **Every commit builds** except between a story's shells and its implementation.
- **Who writes the code**: the developer reviews each gate; Claude implements (as in spec 002).

**Organization**: Phases by user story: US1 and US2 (P1), then US5, US3, US4 (P2), then US6 (P3). US5 comes before
US3 and US4 because the masked-sample counts (US1 scenarios 1-2, SC-001, SC-002) need the bridge's identifications;
US3 and US4 refine the leases and the order of saving US1 builds; US6 documents everything.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: The user story the task belongs to (US1-US6)
- Paths are relative to `sdk/` unless they start at the repository root (`samples/`, `README.md`)

## Not in this slice

- Tracing a telemetry to its document (research, "Later"); wipe signals beyond the reused key (R14, "later").
- Forestry.ADX.PapiNet (papiNet's own messages); Forwarding and Quality documents.
- Removing copies already stored; `UniqueStems()` and `UniqueLogs()` stay for them.
- Releasing any package.

---

## Phase 0: Confirmation and setup

- [x] T001 Developer confirms research R1-R15 and the Forestry.StanForD constitution 3.0.0 amendment (C6); any change goes into research.md, data-model.md and the contract first (2026-12-13: R1-R15 confirmed by the developer)
- [x] T002 [P] Spec consistency before code: in `azure/Forestry.ADX/specs/003-identity-observer/spec.md` US5's table, StanForD's scope becomes `MachineKey`, block of `StemKey / 100000` (R8, R12); in `plan.md`, Constraints say "one open decision per key" (not "one stem's logs") and the research list says R1-R15 (2026-12-13: done with the tasks)
- [x] T003 [P] Test clock (R13): `Microsoft.Extensions.TimeProvider.Testing` at its latest stable version, test-only, in `../eng/packaging/Directory.Support.Packages.props`, referenced by `azure/Forestry.ADX/test/Forestry.ADX.Tests.csproj`; an internal `TimeProvider` on the client (`AzureDataExplorerClientOptions`, internal setter, `TimeProvider.System` by default) that tests replace via `InternalsVisibleTo` (2026-12-13: `Microsoft.Extensions.TimeProvider.Testing` 10.11.1 was already in `Directory.Support.Packages.props` for Forestry.Core; the test project references it; `AzureDataExplorerClientOptions.TimeProvider` internal, `TimeProvider.System` by default; `FakeBlobStorage.CreateOptions()` passes the fake's clock)
- [x] T004 [P] `azure/Forestry.ADX/test/Fixtures/FakeBlobStorage.cs` (R6, R13): Put Blob (with `If-None-Match: *` → 409 `BlobAlreadyExists` when present; with `x-ms-lease-id` → 412 `LeaseIdMismatch`/`LeaseIdMissing` unless it matches the held lease), Get Blob (404 `BlobNotFound`), Lease Blob `acquire` (15 s; 409 `LeaseAlreadyPresent` while another holds it), `renew`, `release` (409 `LeaseIdMismatchWithLeaseOperation` / `LeaseNotPresentWithLeaseOperation` as Blob Storage does); leases expire on the fake's `TimeProvider`; scriptable failures by call kind (`PutBlob`, `GetBlob`, `Lease`) and blob, as for blocks; a helper reading a manifest blob back as JSON (2026-12-13: done; `FakeBlobStorage(TimeProvider?)` with `Time`; `BlobCall.PutBlob`, `GetBlob`, `Lease`; acquire takes 15-60 s or -1 and returns `x-ms-lease-id`; an expired lease is renewed when nobody took the blob meanwhile; helpers `ReadJson`, `Seed`, `IsLeased`, and `Hold` (another upload's lease); checked by a throwaway test, the 75 tests still pass); 2026-12-13: the clock is handed over in `FakeBlobStorage.Clock.cs` (a partial method), linked by Forestry.ADX.StanForD's tests, which now see Forestry.ADX's internals; the upload sample's tests link only `FakeBlobStorage.cs` and keep the system clock (T004's version broke their build)
- [x] T005 [P] `azure/Forestry.ADX/test/Fixtures/TestPart.cs` and `TestDocuments.cs`: `TestPart : Telemetry` (`Source`, `Contract`, `Sequence` (its reading's), `Index`, `Value`) completed inside its `TestReading`, so parts reach observers before their reading, as logs before their stem; `TestDocuments` builds documents of readings with 0-N parts each, and a document cut inside a reading (parts without their reading) (2026-12-13: done; `Create` gains `parts` (per reading, valued by index), `firstSequence`, `value` and `orphanParts` (parts at the document's end of a reading that never comes, so the document stays well-formed); parts reach observers before their reading, checked by a throwaway test; `TestPart` added to the deserialize and serialize options)
- [x] T006 [P] `azure/Forestry.ADX/test/Fixtures/TestIdentification.cs` (written once T013 declares the types): `TestIdentification : TelemetryIdentification`, `Name` `test`; a reading → `Identified([Source, Contract], Sequence, "{Value}:{first part's Value or 0}")`; a part → `Follows([Source, Contract], Sequence, "{reading Value}:{Value}")`; anything else → null; a switch for "no fingerprint"; `TestBlobDefinition` also partitions `TestPart` under `part/` (2026-12-13: done; the fixtures gained what Harvesting has: `TestReading.FirstPartValue` (as `Stem.ButtLogLength`) and `TestPart.ReadingValue` (as `Log.DBH`), written by `TestDocuments`, so a reading and its first part give one fingerprint, e.g. `0.5:1`; `WithFingerprint` is the switch, `Calls` counts the questions; parts go under `part/contract={Contract}`, named `{Source}-{Sequence}-{Index}`)

**Checkpoint**: fixtures build; the existing 75 Forestry.ADX tests still pass.

---

## Phase 1: Foundational (blocks every story)

**Purpose**: the public surface of the contract, declared but not yet working, and the Harvesting members every
identification reads.

- [x] T007 [P] Forestry.StanForD.Harvesting `stanford/Forestry.StanForD.Harvesting/src/Metrics/Stem.cs`: `ButtLogLength` (`int`, "the butt log's machine length (M1); 0 for a stem without logs", R3), and `src/Metrics/Log.cs`: `DBH` (`int`, "its stem's DBH, copied as the contract and `MachineUserID` are", R2); both flat single values (C0) (2026-12-13: done; both in the data model of StanForD spec 001, which `TelemetryShapeTests` checks)
- [x] T008 [P] Forestry.StanForD.Harvesting tests in `stanford/Forestry.StanForD.Harvesting/test/StemMetricTests.cs`: a stem's `ButtLogLength` is its first log's `MachineLength`; `0` without logs; every log's `DBH` equals its stem's (masked samples, every document); `TelemetryShapeTests.cs` and `PublicSurfaceTests.cs` list the two members (2026-12-13: done in `StemMetricTests.cs`: the fragment's butt log lengths 491 and 490, 0 without logs, logs' DBH 399, 399, 352, and every committed masked sample; `TelemetryShapeTests` covers the members through the data model; `PublicSurfaceTests` lists `MetricIdentification`)
- [x] T009 Forestry.StanForD.Harvesting policies: `src/Policies/DimensionPolicies.cs` sets the stem's `ButtLogLength` when its first log completes (the lowest `LogKey`, R3); the log identification policy copies the stem's `DBH` onto the log (FR-015) (depends on T007) (2026-12-13: done; found that `Stem.DBH` was copied when `SingleTreeProcessedStem` completed, after its logs: `SingleTreeProcessedStemPolicy` now copies it as soon as it is read, through the policy's `Set` hook; DBH comes before the logs in all 804 stems of the committed samples. `ButtLogLength` is set by the first log to complete, as 0 when that log has no machine length, so a later log never stands in for it)
- [x] T010 [P] Forestry.StanForD.Harvesting `src/MetricIdentification.cs` (R15, FR-018): `public abstract class MetricIdentification` with `StemId(Stem)` and `LogId(Log)`, and `MetricIdentification.StanForD` building `{MachineKey}_{StemKey}` and `{MachineKey}_{StemKey}_{LogKey}` with `Identification.Create`; `HarvestingOptions.MetricIdentification` defaulting to it (2026-12-13: done; null refused)
- [x] T011 Forestry.StanForD.Harvesting: rename `src/Policies/IdentificationPolicies.cs` to `MetricIdentificationPolicy.cs` (the stem and log classes `StemMetricIdentificationPolicy`, `LogMetricIdentificationPolicy`); they set the dimensions first (contract, `MachineUserID`, a log's `StemKey` and `DBH`), then `Id` from `HarvestingOptions.MetricIdentification` (depends on T009, T010) (2026-12-13: done; the policies also set `MachineKey`, and on a log `ObjectKey`, before the `Id`, so StanForD's and papiNet's identifications see them; the dimension policies set them again later, unchanged); 2026-12-13, regrouped (R15): the identification region holds only `MachineKey` and the keys, the contract, `MachineUserID` and `MachineOwnerID` are dimensions; checks and dimensions moved to the dimension policies, and the identification policy only sets `Id`, after every other policy; `Harvesting.kql` columns reordered, the Harvesting README's example lines too
- [x] T012 [P] Forestry.StanForD.Harvesting tests in `test/IdentificationTests.cs`: StanForD's `Id` unchanged by default (existing tests stay green); a replacement `MetricIdentification` is used for every stem and log; it sees the dimensions already set (2026-12-13: done; 133 Harvesting tests pass, 1 skipped without the originals); 2026-12-13: six Harvesting tests that held every sample document at once (`EndToEndTests`, `ObservingSamplesTests` twice, `RoundTripTests`, `SampleCountsTests`, `RealDocumentsTests`) and T008's own now read one document at a time: the local samples are 486 MB of XML, and the test process reached about 6 GB, warning of low memory; the policies are one per file (`StemPolicies.Latitude.cs`, `LogPolicies.Volume.cs`, ...), helpers in `StemMetrics.cs`, `ConditionalMapping.cs`, `Dimensions.cs`
- [x] T013 Forestry.ADX surface (contract): `azure/Forestry.ADX/src/TelemetryIdentification.cs` with `TelemetryIdentification` (`Name`: "a-z, 0-9 and -"), `TelemetryIdentity` (`Identified`, `Follows`; "scope parts and key not empty", `ArgumentException` otherwise; `Scope`, `Key`, `Fingerprint`, `IsFollower`), `IdentityReaction { Fail, Ignore, Set }`; `src/UploadOptions.cs` gains `CreateIdentification`, `MaxManifestWait` (30 s), `MaxManifestSize` (16 MiB), `InvalidIdentity` (`Fail`), `FingerprintMismatch` (`Set`); `src/UploadResult.cs` gains `Copies`, `Manifests` and `UploadedManifest` (`Name`, `Added`, `Saved`); `src/AzureDataExplorerDiagnostics.cs` with the three constants. Declared, empty results until the stories fill them (2026-12-13: done; `UploadResult`'s constructor takes `copies` and `manifests` as optional, empty until US1)
- [x] T014 [P] `azure/Forestry.ADX/src/ManifestNames.cs` (R5): internal escaping, `a-z A-Z 0-9 .` kept, every other character `=` and its UTF-8 bytes in upper-case hex, parts joined with `-`, under `manifest/{identification}/{scope}.json`; tests in `test/ManifestTests.cs` for `Skördare 7/B` → `Sk=C3=B6rdare=207=2FB`, `-` → `=2D`, `=` → `=3D`, and `Skordare-7-B` getting another name (2026-12-13: done; an identification name outside `a-z 0-9 -` throws `InvalidOperationException`; also tested: a joiner inside a part, and a character outside the BMP)
- [x] T015 [P] `azure/Forestry.ADX/src/Manifest.cs` (R4): internal schema version 1 (`version`, `identification`, `scope` as written, `keys`: key → fingerprints, `[]` without fingerprints) with `System.Text.Json`, read and written; a newer `version` → `InvalidDataException` naming it; tests in `test/ManifestTests.cs` for the R4 example round-tripping (2026-12-13: done; written with `Utf8JsonWriter`, keys in the order added; anything unreadable, e.g. `keys` not an object, is an `InvalidDataException` naming the manifest)

**Checkpoint**: everything builds; Forestry.StanForD.Harvesting's tests pass with the new members; Forestry.ADX's
existing tests pass with the surface declared.

---

## Phase 2: User Story 1 - A copy is not stored again (Priority: P1) 🎯 MVP

**Goal**: an upload with an identification stores only readings (stems) new to their manifest, each with its parts
(logs); copies are left out and counted; the manifest is leased, saved after the commits, released.

**Independent Test**: two test documents of one source, the second repeating readings of the first, into the fake;
the second's blobs hold only its new readings and their parts.

### Tests for User Story 1 (shells first)

- [x] T016 [P] [US1] Shells in `azure/Forestry.ADX/test/ManifestTests.cs`: a repeated reading and its parts are left out and counted in `Copies` by type (scenario 1, with test documents); the same documents in reverse and shuffled order store the same readings (scenario 2); a document of copies only commits no blob and counts every reading and part (scenario 3); a document uploaded twice stores nothing the second time and leaves the manifest's content unchanged (scenario 4); a reading repeated inside one document is stored once (data model); a reading without parts decides on its own (R2); no identification configured → spec 001's behaviour, no manifest call (R1) (2026-12-13: 9 cases; scenario 2 in three orders of three overlapping documents; the repeat inside one document by concatenating two; without an identification passes already)
- [x] T017 [P] [US1] Shells in `azure/Forestry.ADX/test/ManifestTests.cs`: the first telemetry of a key decides and later parts pass at once, nothing held (a part reaches the writer before its reading completes, R2); the key is recorded only when its reading completes (R2); an open key at the end with `InvalidIdentity = Fail` fails, nothing committed; with `Set` or `Ignore` the parts already passed stay stored, the key is not recorded (R10, edge case); a telemetry the identification returns null for: `Fail` (default) throws `InvalidDataException`, `Ignore` counts it in `Ignored`, `Set` stores it (FR-010); a telemetry the blob definition ignores never reaches the manifest (R1) (2026-12-13: 9 cases; a reading that never comes is the orphan parts at a document's end (T005); the unplaceable telemetry is `UnplaceableIdentification`, `TestIdentification` except one sequence; "parts pass before their reading" and `Set` for an unplaceable telemetry pass already, true today, guarded from now on)
- [x] T018 [P] [US1] Shells in `azure/Forestry.ADX/test/ManifestTests.cs`: a missing manifest is created empty with `If-None-Match: *` (a 409 `BlobAlreadyExists` is fine); one lease per scope taken at the scope's first telemetry; the manifest saved with `x-ms-lease-id` after every commit, then released; `Manifests` names each manifest with its `Added` count and `Saved`; a document with two scopes holds two manifests to the end; keys and scopes compared as written (FR-009); a manifest over `MaxManifestSize` fails naming it (R8) (2026-12-13: 8 cases; "one lease per scope at its first telemetry" checks the lease from the second telemetry on, since the caller's observer may run before the upload's; the large manifest is seeded with 100 keys against `MaxManifestSize` 1,024)
- [x] T019 [US1] **Test review gate**: the developer reviews T016-T018's shells; changes go into the shells, the spec or research first (2026-12-13: reviewed by the developer, no changes)

### Implementation for User Story 1

- [x] T020 [US1] `azure/Forestry.ADX/src/ManifestOperations.cs` (R6): internal Put Blob (`If-None-Match: *`, `x-ms-lease-id`), Get Blob (bounded by `MaxManifestSize`), Lease Blob acquire/renew/release, through Forestry.Core's pipeline as the block calls are (2026-12-13: done; `CreateAsync` returns false on `BlobAlreadyExists`, `AcquireLeaseAsync` null on `LeaseAlreadyPresent` (the caller waits, US3), other refusals throw `ClientResultException` naming the manifest; Get Blob reads unbuffered and stops past `MaxManifestSize`, so a large manifest is never held whole; Put Blob sends `x-ms-blob-type: BlockBlob`, which real Blob Storage requires; the client holds the operations as internal `Manifests`; 6 tests in `ManifestOperationsTests.cs`)
- [x] T021 [US1] `azure/Forestry.ADX/src/ManifestLeases.cs` (minimal for US1): acquire when a scope's first telemetry comes, release at the end; waiting and renewing come in US3 (2026-12-13: done; a manifest is created when missing, leased, then read; one held by another upload fails at once with `TimeoutException` until US3 waits; saving reports a failed save in `Saved` rather than throwing (R7); a failed release is left to expire with its 15 s lease)
- [x] T022 [US1] `azure/Forestry.ADX/src/IdentityObserver.cs` (R1, R2, R10): internal observer wrapping the `TelemetryObserver`; asks the blob definition's partition first; per scope the leased manifest in memory; per key one open decision (stored or dropped), opened by the first telemetry of the key, followed by later followers and the identified telemetry, recorded and closed when the identified telemetry completes; copies counted by type; null identities and open keys at the end by `InvalidIdentity`; holds no telemetry (FR-013) (2026-12-13: done; the last scope is remembered, so consecutive telemetries of one scope don't escape its name again; a listed key with another fingerprint is stored and its fingerprint added, as `FingerprintMismatch`'s default `Set`, until US2 (T029) adds the event and the other reactions; with `InvalidIdentity = Fail`, open keys at the end fail the upload and the telemetry observer hears it, so nothing is committed)
- [x] T023 [US1] `azure/Forestry.ADX/src/AzureDataExplorerClient.cs` and `ObservedDeserialization.cs`: with `CreateIdentification` set, one identification per upload and the `IdentityObserver` in front of the `TelemetryObserver`; after every commit succeeded, the manifests saved, then released; on any failure released unsaved (R7); `UploadResult.Copies`, `Ignored` (blob definition and `Ignore` reactions together) and `Manifests` filled (R9) (2026-12-13: done; `CreateIdentification` returning null throws `InvalidOperationException`; the manifests are saved when no blob is `NotCommitted` (`AlreadyUploaded` counts as stored); the release runs in `finally`, so every failure releases unsaved)
- [x] T024 [US1] Run `azure/Forestry.ADX/test`: US1's tests and the existing ones pass (2026-12-13: 125 passed in Forestry.ADX, 59 in Forestry.ADX.StanForD, 13 in the upload sample; one shell was fixed: the ignored-telemetry test now registers `TestNote` as a telemetry, as `BlobDefinitionTests` does, or notes are never read)

**Checkpoint**: US1 works on its own with test documents: an MVP of the manifest without waiting, renewal or
interpretations.

---

## Phase 3: User Story 2 - A reused key keeps its stem (Priority: P1)

**Goal**: a key listed with other fingerprints is a likely wipe: a `FingerprintMismatch` event, then `FingerprintMismatch`'s reaction.

**Independent Test**: upload a test document, then one whose readings reuse its keys with other values; the second's
readings are stored and the manifest holds both fingerprints.

### Tests for User Story 2 (shells first)

- [x] T025 [P] [US2] Shells in `azure/Forestry.ADX/test/ManifestTests.cs`: a listed key with another fingerprint is stored with its parts and the manifest holds both fingerprints (scenario 1); without a fingerprint a listed key is a copy whatever its values (scenario 3); `FingerprintMismatch = Ignore` leaves the reading and its parts out, counted in `Ignored`, manifest unchanged; `FingerprintMismatch = Fail` throws `InvalidDataException` naming the manifest and key, nothing committed (scenario 4) (2026-12-13: 5 cases; a key reused inside one document added, as T029 counts a key recorded earlier in the upload as listed; scenario 1, the reuse inside a document and "without a fingerprint" pass already, since US1 stores a mismatch as `Set`; the `Fail` shell expects the key quoted, `'2'`; fixture: a part's blob name now carries its document's creation time, as a reading's does, or a later document's parts collided with an earlier one's blob)
- [x] T026 [P] [US2] Shells in `azure/Forestry.ADX/test/DiagnosticsTests.cs` (new): an `EventListener` on `Forestry-ADX` receives one `FingerprintMismatch` event per likely wipe with the identification's name, the manifest's name, the key, the new fingerprint, the listed fingerprints and the reaction, for each of `Set`, `Ignore` and `Fail`; none for a copy or without fingerprints; the `fingerprint-mismatch` counter increments; nothing written holds the fake token (S0) (2026-12-13: 7 cases; each test uploads a contract of its own and listens only to its manifest, since an event source is one per process and test classes run in parallel; the payload as the shells expect it: `identification`, `manifest`, `key`, `fingerprint`, `listedFingerprints` joined with `", "` and `reaction` by name, all text; the counter's increments are added up over 1 s intervals until they reach two)
- [x] T027 [US2] **Test review gate**: the developer reviews T025-T026's shells (2026-12-13: reviewed by the developer, no changes)

### Implementation for User Story 2

- [x] T028 [US2] `azure/Forestry.ADX/src/AzureDataExplorerDiagnostics.cs` (R14): internal `EventSource` `Forestry-ADX` with event `FingerprintMismatch` (identification, manifest, key, fingerprint, listed fingerprints, reaction) and an `IncrementingEventCounter` `fingerprint-mismatch`, as Forestry.Raindrop's `Identity.EventSource.cs` (2026-12-13: done; nested as internal `AzureDataExplorerDiagnostics.Log`, beside the public names; every payload field is text, the listed fingerprints joined with `", "` and the reaction by name; the counter counts every likely wipe, listened to or not; Warning level)
- [x] T029 [US2] `azure/Forestry.ADX/src/IdentityObserver.cs`: a decision whose key is listed (or recorded earlier in the upload) without its fingerprint writes the event, then reacts by `FingerprintMismatch`: `Set` stores and adds the fingerprint when the identified telemetry completes; `Ignore` drops and counts in `Ignored`; `Fail` throws (2026-12-13: done; a key's decision is now `Store`, `Copy` or `Ignore`, taken by its first telemetry and followed by the rest; a `Fail` names the manifest, the key, the new and the listed fingerprints)
- [x] T030 [US2] Run `azure/Forestry.ADX/test`: US1's and US2's tests pass (2026-12-13: 137 passed in Forestry.ADX, 59 in Forestry.ADX.StanForD, 13 in the upload sample)

**Checkpoint**: US1 and US2 work with test documents.

---

## Phase 4: User Story 5 - Choose the interpretation (Priority: P2)

**Goal**: Forestry.ADX.StanForD's three identifications, each one setting for the metrics' `Id` and the upload's
rule; `forestry-ai` by default. Proves US1 and US2 on the masked samples.

**Independent Test**: upload the 20 masked documents of 03687424 with each identification; manifests named and filled
as R12's table; 6,024 stems and 16,659 logs stored.

### Tests for User Story 5 (shells first)

- [x] T031 [P] [US5] Shells in `azure/Forestry.ADX.StanForD/test/IdentificationTests.cs`: each identification stores 6,024 stems and 16,659 logs for 03687424 oldest first, newest first and shuffled (US5 scenario 1, US1 scenarios 1-2, SC-001); a document uploaded twice stores nothing the second time (US1 scenario 4); `papinet`: a stem key again in another object is a new stem (scenario 2); a non-GUID `MachineKey` compared as written (scenario 3); the simulated wipe (half of each machine's stems given the other half's keys and stem numbers, as `KustoTests` does (R13)) keeps at least 99.9% of the reused keys' stems with `forestry-ai` (US2 scenario 2, SC-002) (2026-12-13: 17 cases in the new `IdentificationTests.cs`; the 9 contract cases and the wipe need the 20 local documents and are skipped elsewhere (`ContractDocumentsFact`/`Theory`), with a frozen clock so a large document cannot outlast its 15 s lease before US3 renews; the copy, other-object and leading-zero cases use the committed 03687424 document (704 stems, 2,619 logs) and run everywhere, each with the expected count per identification; the wipe maps the machine's distinct stems by key, the second half taking the first half's keys and stem numbers in every document; to let the shells compile, `HarvestingIdentification` and `UseIdentification` are declared, throwing `NotImplementedException` until T035-T036)
- [x] T032 [P] [US5] Shells in `azure/Forestry.ADX.StanForD/test/IdentificationTests.cs`: `UseIdentification` sets both sides: stems' and logs' `Id`s as R12's table (`forestry-ai` `{MachineUserID}_{contract}_{StemKey}`, `papinet` `{MachineKey}_{ObjectKey}_{StemKey}`, `stanford` `{MachineKey}_{StemKey}`, a log adding `_{LogKey}`) and manifests under `manifest/{name}/` with R12's scopes (scenario 4, FR-018); `AddHarvesting()` uses `forestry-ai` (FR-016); the butt log's fingerprint `StemNumber:DBH:MachineLength` equals the stem's `StemNumber:DBH:ButtLogLength`; a stem without logs gives `StemNumber:DBH:0`; Forestry AI's `Id` with a `MachineUserID` holding `_` and an empty contract (`H9__619254`) read from the right; `stanford`'s scope carries the block `StemKey / 100000` (R8) (2026-12-13: 13 cases; Ids and manifest names checked against R12's table from the stored columns, on the committed 108-stem document; the default checked with and without `AddHarvesting()`)
- [x] T033 [P] [US5] Shells in `azure/Forestry.ADX.StanForD/test/KustoTests.cs`: `Stems` declares `ButtLogLength:int`, `Logs` declares `DBH:int`; `UniqueStems()` groups by `Contract, MachineUserID, StemKey, StemNumber, DBH, ButtLogLength` and still gives 6,024 for 03687424 (FR-015) (2026-12-13: 4 cases in `KustoTests.cs`; the two columns pass already (added with the foundation); the grouping now expected is FR-015's, `ButtLogLength` in place of `SpeciesGroupKey`, so `ReusedKey_ItShould_BeAnother`'s `SpeciesGroupKey` row became `ButtLogLength`; the contract's `UniqueStems()` count, with the identification switched off so every copy is stored, gives 6,024 already with today's grouping too)
- [x] T034 [US5] **Test review gate**: the developer reviews T031-T033's shells (2026-12-13: reviewed by the developer, no changes)

### Implementation for User Story 5

- [x] T035 [US5] `azure/Forestry.ADX.StanForD/src/HarvestingIdentification.cs` (R12, R15): `ForestryAI`, `PapiNet`, `StanForD`, each with `Name`, a `MetricIdentification` (Forestry AI's and papiNet's here; StanForD's is `MetricIdentification.StanForD`) and `CreateIdentification()` returning the upload rule (a stem → `Identified`, a log → `Follows` with the fingerprint its stem would give; scopes, keys and fingerprints as R12's table); Forestry AI's `Id` joined with `Identification.Delimiter`, not `Identification.Create` (the contract keeps its leading zero) (2026-12-13: done; one stateless `TelemetryIdentification` per identification, shared by every upload; a stem or log without the values its scope needs (an empty contract or machine user id for `forestry-ai`, an empty machine key for the other two) gets no identity, an invalid identity; the butt log's fingerprint uses its `MachineLength`, equal to the stem's `ButtLogLength`)
- [x] T036 [US5] `azure/Forestry.ADX.StanForD/src/HarvestingUpload.cs`: `UseIdentification(this UploadOptions, HarvestingIdentification)` sets `CreateDeserializeOptions` to `new DeserializeXmlOptions().AddHarvesting(h => h.MetricIdentification = identification.MetricIdentification)` and `CreateIdentification` to the rule; `CreateOptions()` uses `ForestryAI` (2026-12-13: done; setting `CreateDeserializeOptions` now drops pooled deserialize options read with the earlier factory (Forestry.ADX), so `UseIdentification` after an upload takes effect; `HarvestingUploadTests` read with Forestry AI's `Id` and skip the manifest, plain JSON, where they read blobs as gzip; a manifest refusal now carries the same role hint as a block refusal (`TelemetryBlockOperations.GetHint`), and the upload sample's tests: without the role both writes are refused; run again, nothing is committed (T052 prints the copies))
- [x] T037 [US5] `azure/Forestry.ADX.StanForD/kusto/Harvesting.kql`: `ButtLogLength:int` on `Stems`, `DBH:int` on `Logs`, `UniqueStems()` grouping by `ButtLogLength` (FR-015) (2026-12-13: the two columns added with the foundation, so `KustoTests` stays green; `UniqueStems()` left for this task) (2026-12-13: done; the script's comments say an upload with an identification stores a copy only after a failure, and name the fingerprint's columns)
- [x] T038 [US5] Run `azure/Forestry.ADX.StanForD/test` and `stanford/Forestry.StanForD.Harvesting/test`: all pass (2026-12-13: Forestry.ADX.StanForD 93 passed, the 11 over the whole contract included (about 6 minutes); Harvesting 133 passed, 1 skipped (it needs the originals), run alone in 7 minutes; the upload sample 13 passed)

**Checkpoint**: the feature works end to end on the masked samples with each identification.

---

## Phase 5: User Story 3 - Uploads of one machine at the same time (Priority: P2)

**Goal**: a leased manifest makes another upload wait; leases are renewed while an upload runs.

**Independent Test**: two uploads against the fake, the second starting while the first holds the lease, on the
test clock.

### Tests for User Story 3 (shells first)

- [x] T039 [P] [US3] Shells in `azure/Forestry.ADX/test/LeaseTests.cs`: a second upload reaching a leased scope waits, then reads the manifest as the first saved it (scenario 1, SC-004); waiting longer than `MaxManifestWait` throws `TimeoutException` naming the manifest, nothing committed (scenario 2); retries after 250 ms doubling to 2 s (R6); an upload outliving 15 s renews every 10 s and once more before the commits and before each save (scenario 3); a renewal refused before the commits fails the upload, after them the manifest is not saved (R6); two uploads taking two scopes in opposite orders: one times out, no deadlock lasts (edge case); waiting pauses the deserialization (R6) (2026-12-13: 8 cases in `LeaseTests.cs`, written with the implementation: the developer waived the review gates of US3 and US4; uploads run on the thread pool while the test moves the fake clock in steps (`Fixtures/IdentifiedUploads.cs`, shared with US4); an observer that blocks holds an upload mid-document; the fake records each call's time and can fail only some lease actions (`leaseAction`) or only calls after the first few (`skip`))
- [x] T040 [US3] **Test review gate**: the developer reviews T039's shells (2026-12-13: waived by the developer: "no need for me to review, the logic is pretty straightforward")

### Implementation for User Story 3

- [x] T041 [US3] `azure/Forestry.ADX/src/ManifestLeases.cs`: acquire with retries on 409 `LeaseAlreadyPresent` (250 ms doubling to 2 s, until `MaxManifestWait`), then `TimeoutException`; one renewal timer per upload every 10 s on the client's `TimeProvider`, and a renewal before the commits and before each save; a lost lease handled as R6; every lease released at the end (2026-12-13: done; the timer renews in the background, and a refusal there marks the lease lost and fails the upload at its next telemetry or before the commits; renewals before the commits and before each save wait for a background renewal still running; the client passes its `TimeProvider`)
- [x] T042 [US3] Run `azure/Forestry.ADX/test`: all pass, none sleeps (2026-12-13: 155 passed in Forestry.ADX; the lease tests ran three times in a row without a failure)

**Checkpoint**: parallel uploads of one scope store each stem once.

---

## Phase 6: User Story 4 - A failure loses no stem (Priority: P2)

**Goal**: commit, then save, then release; any failure before the save leaves the manifest as it was.

**Independent Test**: the fake fails at each step; the next upload of the same document never loses a stem.

### Tests for User Story 4 (shells first)

- [x] T043 [P] [US4] Shells in `azure/Forestry.ADX/test/ManifestFailureTests.cs`, one per row of R7's table: a failure before the commits (nothing committed, manifest unchanged and released); a commit refused (some committed, manifest released unsaved, `Saved` false); a failure after the commits, before or during the save (next upload stores the stems again: duplicates, SC-003); a manifest released unsaved is read at its last saved version (scenario 3); cancellation at each step behaves as a failure; a manifest not readable throws `InvalidDataException`; a lease or manifest call refused throws `ClientResultException` (contract) (2026-12-13: 10 cases in `ManifestFailureTests.cs`; cancellation while reading and while waiting (the commits and the save are not cancellable, spec 001); a refused lease, Get Blob or Put Blob carries the role hint)
- [x] T044 [US4] **Test review gate**: the developer reviews T043's shells (2026-12-13: waived by the developer, as T040)
- [x] T045 [US4] Implement what T043 shows missing in `azure/Forestry.ADX/src/AzureDataExplorerClient.cs`, `IdentityObserver.cs` and `ManifestLeases.cs` (R7: release unsaved on every path, `Saved` in the result) (2026-12-13: nothing missing: every row of R7's table already held with US1 and US3; the release runs in `finally`, so every failure path releases unsaved)
- [x] T046 [US4] Run `azure/Forestry.ADX/test`: all pass (2026-12-13: 155 passed in Forestry.ADX)

**Checkpoint**: no failure at any step loses a stem.

---

## Phase 7: User Story 6 - The result and the README say what happened (Priority: P3)

**Goal**: the result tells copies from ignored telemetries; each README explains the identification, the manifest,
the fingerprint and the limits; every C# example is a test.

- [x] T047 [P] [US6] Shells in `azure/Forestry.ADX/test/ManifestTests.cs`: `Copies` and `Ignored` by type side by side; `Manifests` with name, `Added` and `Saved` (scenario 1) (2026-12-13: `UploadAsync_ItShould_CountCopiesBesideIgnored`, written with the implementation; `Manifests` was covered by T018's `ListTheManifestsInTheResult`)
- [x] T048 [US6] **Test review gate**: the developer reviews T047's shells and the README outlines of T049-T052 (2026-12-13: waived by the developer for US6 and the polish, as T040)
- [x] T049 [P] [US6] `azure/Forestry.ADX/README.md` (FR-014, D0): the identification abstraction, the manifest (place, schema, the R4 example read part by part, size about 25 bytes a stem, the measured range and `MaxManifestSize`), leases and waiting, the order of saving, `IdentityReaction` and the `FingerprintMismatch` event, `Copies` beside `Ignored`; examples compiled in `test/ReadmeTests.cs` (2026-12-13: "Leaving out copies" with a terms table, the manifest, followers, a key used again, invalid identities, uploads at the same time, the order of saving; options and "Planned" (#216) updated; two examples in `ReadmeTests.cs`)
- [x] T050 [P] [US6] `azure/Forestry.ADX.StanForD/README.md`: the three identifications (R12's table, `Id` included), `UseIdentification`, the fingerprint and why (M1 lengths, stem number, DBH), the likely wipe and that only `forestry-ai` can show one, one machine per contract as unconfirmed, blobs uploaded before this feature; examples in `test/ReadmeTests.cs` (2026-12-13: "Identifications" with the fingerprint and limits; the preset table; "Counting each stem and log once" now checks the butt log length, and says the regrouping was not run on the cluster yet; one example in `ReadmeTests.cs`. The old 0.22% wipe figure, measured with the species group, was dropped, not measured again)
- [x] T051 [P] [US6] `stanford/Forestry.StanForD.Harvesting/README.md` and `CHANGELOG.md`: `ButtLogLength`, `Log.DBH`, `MetricIdentification` and the policy rename; `stanford/Forestry.StanForD/README.md` "Identification" rewritten for constitution 3.0.0 (StanForD's the default, others configured outside the StanForD packages) (2026-12-13: the policies are internal, so the CHANGELOG names the change, not class names)
- [x] T052 [P] [US6] `samples/stanford/upload/`: prints `Copies`, `Ignored` and `Manifests` (plan) (2026-12-13: one line each for copies and ignored by type, and a line per manifest; the sample README says so; the second-run test checks them)
- [x] T053 [US6] Run every touched test project: all pass (2026-12-13: Forestry.ADX 157 passed and both performance gates; Forestry.ADX.StanForD 94 passed, the 11 over the whole contract included; the upload sample 13 passed; Harvesting changed only in docs, its last run 133 passed, 1 skipped)

---

## Phase 8: Polish and cross-cutting concerns

- [x] T054 [P] `azure/Forestry.ADX/test/PerformanceTests.cs` and `azure/Forestry.ADX.StanForD/test/PerformanceTests.cs`: with an identification configured, within the existing margin (SC-006) (2026-12-13: a manifest grows with its keys by design, bounded by `MaxManifestSize`, so "the existing margin" became the block plus the manifest's own growth, measured on its own, with 2% slack: without an identification the growth was 2 KB, with one 36.2 MB for 180,000 more keys plus about 300 KB. The bridge's document gives each repeat its own stem keys, else every repeat is a copy; its old test runs without an identification. The measuring fake now answers manifest calls)
- [x] T055 [P] CHANGELOGs of Forestry.ADX (`Ignored` rename, identification, manifest, diagnostics) and Forestry.ADX.StanForD (identifications, `UseIdentification`, `.kql` columns) (2026-12-13)
- [x] T056 Run quickstart.md's automated table (rows 1-19) and record each result in quickstart.md (2026-12-13: a result column; row 16's second upload is not tested on its own, as noted there)
- [x] T057 Developer runs quickstart.md's manual steps on a real cluster (SC-005) and records the counts (2026-12-14: counts exact, manifest 6,024 keys at 25.7 bytes a key; two uploads at once: one timed out, likely starvation by back-to-back re-leasing, see quickstart.md and #219)
- [ ] T058 Commit Forestry.StanForD's constitution 3.0.0 with this spec's merge (it takes effect on merge to `main`); update #191 and its story issues to what was built

---

## Dependencies and execution order

### Phases

- **Phase 0** (T001-T006): T001 first; T002-T005 in parallel; T006 after T013.
- **Phase 1** (T007-T015): blocks every story. Harvesting (T007-T012) and Forestry.ADX (T013-T015) in parallel.
- **US1** (T016-T024) → **US2** (T025-T030): US2 extends US1's observer.
- **US5** (T031-T038): after US1 and US2 (the masked-sample counts and the wipe need both).
- **US3** (T039-T042) and **US4** (T043-T046): after US1; independent of each other, but both touch
  `ManifestLeases.cs`, so one after the other.
- **US6** (T047-T053): after the stories it documents.
- **Polish** (T054-T058): last.

### Within each story

Shells → review gate → implementation → run the tests. No code before the gate (C5).

## Parallel examples

```text
Phase 0:  T002, T003, T004, T005 together
Phase 1:  T007 + T010 (Harvesting) beside T013, T014, T015 (Forestry.ADX)
US1:      T016, T017, T018 (one file, written together as one review)
US5:      T031, T032 (IdentificationTests.cs) beside T033 (KustoTests.cs)
US6:      T049, T050, T051, T052 together
```

## Implementation strategy

1. **MVP**: Phase 0, Phase 1, US1. Copies are left out with test documents; validate before going on.
2. **P1 complete**: US2: a likely wipe is stored and reported.
3. **Real data**: US5: the masked samples, each identification, the one setting.
4. **Robust**: US3, then US4.
5. **Explained**: US6, then the polish and the real cluster (SC-005).

## Story issues under #191 (posted 2026-12-13)

| Issue | Story | Title | Tasks |
|---|---|---|---|
| #209 | Setup | Harvesting members and the identification surface | T001-T015 |
| #210 | US1 | A copy is not stored again | T016-T024 |
| #211 | US2 | A reused key keeps its stem (likely wipe, `FingerprintMismatch`) | T025-T030 |
| #212 | US5 | One identification setting: `forestry-ai`, `papinet`, `stanford` | T031-T038 |
| #213 | US3 | Uploads of one machine at the same time | T039-T042 |
| #214 | US4 | A failure loses no stem | T043-T046 |
| #215 | US6 | The result and the READMEs, then the polish | T047-T058 |
