---

description: "Task list for metrics without an Id (spec 005)"
---

# Tasks: Metrics without an `Id`

**Input**: [plan.md](plan.md), [spec.md](spec.md), [research.md](research.md) R54-R62, [data-model.md](data-model.md),
[contracts/public-api.md](contracts/public-api.md), [quickstart.md](quickstart.md) and
`.specify/memory/constitution.md` 4.0.0.

**Board**: no issue yet.

**Tests**: required (constitution C6). The new tests come first, as shells, and the developer reviews them at **one test
review gate** (T008) before any code. There is one gate, not one per story, since there are only a few new tests and the
rest of the work is removals.

- **Tests follow A4**: steps labelled `// Arrange`, `// Act`, `// Assert`.
- **Words** follow `doc/Terms.md`: *duplicate*, not *copy*, in text that is written or rewritten here. Names in the code
  that say `Copies` or `Upload` stay (P3).

## Format: `[ID] [P?] [Story] Description`

- **[P]**: can run in parallel (other files, nothing unfinished it depends on)
- **[Story]**: US1-US3 in the spec
- Paths are from the repository root. `StanForD/`, `Harvesting/` and `Forwarding/` stand for
  `sdk/stanford/Forestry.StanForD/`, `sdk/stanford/Forestry.StanForD.Harvesting/` and
  `sdk/stanford/Forestry.StanForD.Forwarding/`; `ADX.StanForD/` for `sdk/azure/Forestry.ADX.StanForD/`

## Not in this spec

New names (P3), resource and storage options, an interpretation of the user's own, a release (R61), and a run against
real Azure (R62).

---

## Phase 1: Setup

- [x] T001 The developer agrees to the plan, R54-R62 (C7) (developer, 2026-12-29). The constitution is amended to 4.0.0 (FR-014)
- [x] T002 The baseline before the change, over all 463 masked documents: `specs/005-remove-id/baseline.cs`, run twice, results in `research.md` R56
- [x] T003 All tests of the five solutions in `quickstart.md` pass before anything changes, so a later failure is this spec's (2026-12-29: 695 passed, 2 skipped)

---

## Phase 2: Test shells for all stories

- [x] T004 [P] [US2] Test shells in `ADX.StanForD/test/HarvestingUploadTests.cs` and `ForwardingUploadTests.cs`: a reading option set before `UseIdentification` is kept after it, in both messages; so is one set after it (US2-3, FR-010). The first fails today
- [x] T005 [P] [US1] Test shell in `StanForD/test/MetricTests.cs`: `Metric` has no members of its own. In `Harvesting/test/TelemetryShapeTests.cs` and `Forwarding/test/TelemetryShapeTests.cs`: no metric has an `Id` (FR-001)
- [x] T006 [P] [US1] Test shells in a new `Forwarding/test/InterpretationTests.cs`, as Harvesting's: over the committed samples, StanForD's and Forestry AI's identities are built from the members alone and none needed is missing (US1-2, FR-004)
- [x] T007 [P] [US1] Test shells in `Harvesting/test/InterpretationTests.cs` and `Forwarding/test/InterpretationTests.cs`: two machines with equal keys are told apart by every interpretation's members (US1-3, C1)
- [x] T008 **Test review gate**: the developer reviews T004-T007 (approved 2026-12-29)

**Checkpoint**: the shells say what will be true afterwards. No code before this.

---

## Phase 3: User Story 2 - Choose the interpretation when writing (Priority: P1)

**Goal**: choosing an interpretation decides which metrics are duplicates, and nothing else.

**Independent test**: T004 passes, and every existing test of what is stored and left out passes unchanged.

- [ ] T009 [US2] In `ADX.StanForD/src/HarvestingUpload.cs` and `ForwardingUpload.cs`, `UseIdentification` sets only `CreateIdentification`, with its doc comment (R57, FR-007, FR-010). The default stays Forestry AI's (FR-008)
- [ ] T010 [US2] In `ADX.StanForD/src/HarvestingIdentification.cs` and `ForwardingIdentification.cs`, remove the property `MetricIdentification` and the classes behind it; join load keys with a private delimiter, the same `_` (R55). Doc comments say members instead of `Id`
- [ ] T011 [US2] In `ADX.StanForD/test/`, change the tests that read `Id` (`IdentificationTests.cs`, `ForwardingIdentificationTests.cs`, `HarvestingUploadTests.cs`) to compare members. Remove the ones that only test how an `Id` is built. **No expected manifest content or count may change** (FR-009)
- [ ] T012 [US2] All ADX.StanForD tests pass, T004 among them

**Checkpoint**: writing no longer needs anything that builds an `Id`.

---

## Phase 4: User Story 3 - Query and compare metrics by named members (Priority: P2)

**Goal**: no script, sample or example uses `Id`.

**Independent test**: the samples print the same figures, and the Kusto tests pass without the column.

- [ ] T013 [P] [US3] Remove `Id:string` from the four tables in `ADX.StanForD/kusto/Harvesting.kql` and `Forwarding.kql`, and `Id` from their comments; the functions do not change (FR-011)
- [ ] T014 [P] [US3] In `ADX.StanForD/test/KustoTests.cs` and `ForwardingKustoTests.cs`, count distinct members instead of distinct `Id`s, and build the test's stems without one. The comparison of columns ignores `Id` until T021 removes it
- [ ] T015 [P] [US3] In `samples/stanford/forwarding/src/ForwardingSample.cs`, group by the members in R59 and name them in the printed sentence; the same sentence in `samples/stanford/forwarding/test/Expected/checkout.txt`, where **nothing else may change** (SC-003, FR-012); `ForwardingSampleTests.cs` compares members
- [ ] T016 [P] [US3] In `samples/stanford/harvesting/test/HarvestingSampleTests.cs`, match logs with stems by machine key and stem key; the comment in `samples/stanford/harvesting/src/HarvestingSample.cs` (FR-012)
- [ ] T017 [P] [US3] Examples in the READMEs name members: `sdk/azure/Forestry.ADX/README.md` (table, query and the note on `Id`), `ADX.StanForD/README.md` (both tables of identifications), `Forwarding/README.md` (both examples) and `samples/stanford/README.md`; the comment in `sdk/azure/Forestry.ADX/src/TelemetryIdentification.cs` (FR-013)
- [ ] T018 [US3] All tests of ADX.StanForD, Forestry.ADX and `samples/stanford/` pass, the READMEs' own among them

**Checkpoint**: nothing outside the StanForD packages uses `Id`.

---

## Phase 5: User Story 1 - Read metrics without choosing an interpretation (Priority: P1) 🎯

**Goal**: metrics have the members that identify them, and no `Id`.

**Independent test**: T005-T007 pass, and the baseline gives the same hashes.

- [ ] T019 [P] [US1] Harvesting: remove `src/MetricIdentification.cs`, `src/Policies/StemPolicies.MetricIdentification.cs`, `src/Policies/LogPolicies.MetricIdentification.cs`, and the setting and the two registrations in `src/HarvestingOptions.cs` (FR-002)
- [ ] T020 [P] [US1] Forwarding: remove `src/MetricIdentification.cs`, its policy in `src/Policies/PartialLoadPolicies.cs`, the line setting `Id` in `src/Policies/ObjectEndPolicies.cs`, and the setting and the registration in `src/ForwardingOptions.cs` (FR-002)
- [ ] T021 [US1] Forestry.StanForD: remove `Id` from `src/Metric.cs` and the file `src/Identification.cs` (FR-001, FR-003, FR-005). Remove the exception for `Id` in T014
- [ ] T022 [US1] Doc comments on `Metric`, `Stem`, `Log`, `PartialLoad`, `ObjectEnd` and `Machine` say which members identify a metric, for each interpretation (D0, FR-013)
- [ ] T023 [US1] Tests of the three StanForD packages, as R60: remove `IdentificationCreateTests.cs`, the `Id` test in `MetricTests.cs` and those replacing `MetricIdentification`; the others compare members. **The tests of what fails do not change** (FR-006). The lists of public types lose `Identification` and `MetricIdentification`. `specs/004-forwarding/data-model.md` loses its two `Id` rows, since `Forwarding/test/TelemetryShapeTests.cs` compares the metrics with it (46 and 11 members)
- [ ] T024 [US1] `Id = string.Empty` leaves the tests of ADX.StanForD that create metrics
- [ ] T025 [US1] All tests of the five solutions pass, and the performance tests (`Category=Performance`) (SC-005)

**Checkpoint**: `Id` is gone.

---

## Phase 6: Proof and paperwork

- [ ] T026 Run `baseline.cs` again: the same counts and hashes as in R56 (SC-001, SC-002). Write the result, and the time per metric, in `research.md`
- [ ] T027 [P] "Identification" in `StanForD/README.md`, `Harvesting/README.md` and `Forwarding/README.md` rewritten around the members, with one line showing how to join them into one text; `StanForD/ARCHITECTURE.md`, which still describes an `Id` from before spec 003 (R59)
- [ ] T028 [P] Next versions (R61) in the four `.csproj` files, and in the four `CHANGELOG.md` files a heading with `(Unreleased)`: the removals under Breaking Changes, that the four are upgraded together, and in ADX.StanForD's that reading options are now kept
- [ ] T029 [P] `doc/Terms.md`: `Id` and `MetricIdentification` leave "Not changed yet" (FR-015)
- [ ] T030 Pack the four packages against their last releases, and accept the removals in `CompatibilitySuppressions.xml`: only what `contracts/public-api.md` lists (`doc/dev/Pipelines.md`)
- [ ] T031 Search code, scripts, samples and READMEs for what is left of a metric's `Id`: only change logs and earlier specs (SC-004)
- [ ] T032 Go through `quickstart.md`'s twelve scenarios, and set the spec's status to Implemented
- [ ] T033 **The developer reviews** the whole change before the pull request

---

## Dependencies

```text
Setup ─▶ shells ─▶ review gate ─▶ US2 writing ─▶ US3 queries, samples ─▶ US1 reading ─▶ proof and paperwork
```

- The order is the opposite of the spec's, so every step builds (R58): `Id` cannot go while anything uses it.
- US3's samples and READMEs do not need US2. Its Kusto tests share their project with US2, so they come after.

## In parallel

- **Shells**: T004-T006, then T007.
- **US3**: T013-T017.
- **US1**: T019 and T020, before T021.
- **Paperwork**: T027-T029.

## How to deliver

One pull request, one commit per phase. Nothing is released from it (R61).
