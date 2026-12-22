---

description: "Task list for uploading Forwarding documents (ADX spec 005)"
---

# Tasks: Upload Forwarding documents

**Input**: Design documents from `specs/005-forwarding-upload/` (plan.md, spec.md, research.md R1-R8, data-model.md,
contracts/public-api.md, quickstart.md); `.specify/memory/constitution.md` 1.3.0.

**Status**: Agreed by the developer, 2026-12-21

**Prerequisites**: the spec, the plan and constitution 1.3.0, agreed by the developer (2026-12-21).

**Board**: #256 (feature), with #250 (setup), #251 (US1), #252 (US2), #253 (US3), #254 (US4) and #255 (documentation, sample
and finish), posted 2026-12-21.

**Tests**: Required (constitution C5). In every story: test shells first, then a **test review gate** where the
developer reviews them, then code. Shells may not compile until the code declares what they call.

- **Every test** has `// Arrange`, `// Act`, `// Assert` (A3) and checks one behaviour.
- **No network** (A3): Blob Storage is `Fixtures/FakeBlobStorage.cs`, shared with Forestry.ADX's tests.
- **Masked samples only** (A4): CI has the 6 committed Forwarding documents. Tests over all 217 are skipped where the
  files are missing, as Harvesting's over contract 03687424.
- **While working**, run the new test classes with `--filter`. The whole Forestry.ADX.StanForD suite takes about
  10 minutes where Harvesting's local documents are present: run it at the end of a phase, on its own.
- **Who writes the code**: the developer reviews each gate; Claude implements.

**Paths** are relative to `sdk/azure/Forestry.ADX.StanForD/` unless they start at the repository root (`sdk/`,
`samples/`). **[P]** can run in parallel with its neighbours.

## Not in this slice

- papiNet's identification, Quality documents, merging small blobs (spec, out of scope).
- Releasing. It needs Forestry.StanForD, Harvesting and Forwarding released first (plan, Release).

---

## Phase 1: Setup

- [x] T001 Reference Forestry.StanForD.Forwarding from `src/Forestry.ADX.StanForD.csproj`, and allow it in `HarvestingUploadTests.Bridge_ItShould_ReferenceOnlyWhatItBridges` (constitution A1)
- [x] T002 Move the contract check, path building and machine name out of `src/HarvestingBlobDefinition.cs` into internal `src/ContractPartitions.cs` and `src/MachineName.cs` (R2); blob names and error messages stay the same
- [x] T003 [P] Add to `test/Fixtures/MaskedSamples.cs` the 6 committed Forwarding documents, the local 217, and an attribute that skips a test where the 217 are missing

**Checkpoint**: every existing test passes; the only one changed is T001's (SC-004, FR-011).

---

## Phase 2: User Story 1 - Upload a Forwarding document (P1)

**Goal**: one call places partial loads and object ends in their folders.

- [x] T004 [US1] Test shells in `test/ForwardingUploadTests.cs`:
  - partial loads and object ends are placed and named as the layout says (US1-1, US1-2, FR-002, FR-003)
  - every partial load and object end of each committed document is in a blob once
  - a `PipeReader` gives the same blobs as a `Stream` (FR-001)
  - the date is taken in UTC
  - a contract that is empty or not digits fails, naming the load or object end, with nothing stored (US1-3, FR-004)
  - one client uploads Harvesting and Forwarding, each with its own preset (US1-4)
  - an amount the machine did not give is `null` in the blob, and one it gave as 0 is 0 (US1-5, FR-008)
  - an 18-digit load key keeps every digit, in the blob and its name (edge case)
  - a document without loads or end stores nothing and succeeds (edge case)
  - `AddForwarding` adjusts one setting and keeps the rest; called twice, it adjusts the same options (FR-001)
- [x] T005 [US1] **Test review gate**: the developer reviews T004 (2026-12-21: approved)
- [x] T006 [US1] Implement `src/ForwardingBlobDefinition.cs` and `src/ForwardingUpload.cs`, without an identification yet

**Checkpoint**: T004's tests pass.

---

## Phase 3: User Story 2 - A copy is not stored again (P1)

**Goal**: 217 documents store 371 partial loads and 5 object ends.

- [x] T007 [US2] Test shells in `test/ForwardingIdentificationTests.cs`:
  - a document uploaded twice stores nothing the second time and counts the copies (CI)
  - all 217 documents, in order, reversed and shuffled, store 371 and 5 (US2-1, SC-001; local)
  - each part of the fingerprint, changed alone, stores the load and reports a likely wipe (US2-2)
  - the same unloading time written with another offset is a copy (R5)
  - an object end with another end date is stored, and is not reported as a wipe (US2-3, R4)
  - a harvester and a forwarder with the same machine user id and contract use separate manifests (US2-4, R3)
  - a partial load's key never equals an object end's (FR-007)
  - `AddForwarding` and a client without it both use Forestry AI's identification (FR-005)
  - a missing machine user id fails the upload, and `InvalidIdentity` can change that
- [x] T008 [US2] **Test review gate**: the developer reviews T007 (2026-12-21: approved)
- [x] T009 [US2] Implement `src/ForwardingIdentification.cs` with `ForestryAI`, and `UseIdentification` in `src/ForwardingUpload.cs`; the preset uses it
- [x] T010 [US2] Performance test in `test/PerformanceTests.cs`: ten times the loads need less than one more block beyond their manifest (SC-002)

**Checkpoint**: T007's and T010's tests pass. This is the first useful version.

---

## Phase 4: User Story 3 - Query the loads in ADX (P2)

**Goal**: a script defines the tables, and queries give each load once.

- [x] T011 [US3] Test shells in `test/ForwardingKustoTests.cs`:
  - each table has the uploaded columns with the right types, `long` for `LoadKey` and `LoadNumber` (US3-1, FR-009)
  - each table's path matches the folder uploaded to
  - the functions group by the columns R7 names, never by `Id`
  - a copy counts once; a reused key with another fingerprint counts twice (US3-2)
  - of two object ends, the one from the latest document is kept (US3-3)
- [x] T012 [US3] **Test review gate**: the developer reviews T011 (2026-12-21: approved)
- [x] T013 [US3] Write `kusto/Forwarding.kql`

**Checkpoint**: T011's tests pass.

---

## Phase 5: User Story 4 - Choose the identification (P3)

**Goal**: StanForD's identification, with only the documentation's keys.

- [x] T014 [US4] Test shells in `test/ForwardingIdentificationTests.cs`:
  - each identification gives the `Id`s, scopes and keys in data-model.md (US4-1, FR-006)
  - all 217 documents store 371 and 5 with StanForD's (SC-001; local)
  - with StanForD's, a machine has one manifest, also when its load keys are dates (R6)
  - with StanForD's, a second object end with the same object key is a copy: the known limit
- [x] T015 [US4] **Test review gate**: the developer reviews T014 (2026-12-21: approved)
- [x] T016 [US4] Implement `ForwardingIdentification.StanForD`

**Checkpoint**: T014's tests pass.

---

## Phase 6: Documentation and sample

- [x] T017 Test shells for the README's Forwarding examples in `test/ReadmeTests.cs`, and in `samples/stanford/upload/test/UploadSampleTests.cs`: `--message forwarding` uploads Forwarding documents, Harvesting stays the default, another value exits with 2 (R8)
- [x] T018 **Test review gate**: the developer reviews T017 (2026-12-21: approved)
- [x] T019 [P] README: upload, layout, identification, the fingerprint and why, the limits (StanForD's object ends, small blobs, `finished` is not `no more loads`), and the ADX functions (FR-010); its "Later" section keeps Quality
- [x] T020 [P] `--message` in `samples/stanford/upload/src/UploadSample.cs`, finding Forwarding documents too; its row in `samples/stanford/README.md`
- [x] T021 `CHANGELOG.md` and the StanForD lines of `sdk/azure/Forestry.ADX/README.md` and the root README, where they say only Harvesting is uploaded

---

## Phase 7: Finish

- [x] T022 Run every test of Forestry.ADX.StanForD, its performance tests and the samples' tests; pack against 1.0.0-rc.3 with no breaking change
- [x] T023 Compare the spec with the code and set its status to Implemented (G0)
- [ ] T024 The developer compares the unloading time in the fingerprint with papiNet's practice (research R9). **Before release** (2026-12-22: compared, kept)
- [x] T025 The check on a real cluster (quickstart, SC-003), with the developer. **Before release** (2026-12-22: passed)

---

## Order

- Phase 1 blocks everything. US2 needs US1; US3 and US4 need US2 but not each other.
- T024 and T025 block a release, not the merge.
