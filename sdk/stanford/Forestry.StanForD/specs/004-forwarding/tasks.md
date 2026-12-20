---

description: "Task list for Forestry.StanForD.Forwarding, what lies at which landing (spec 004)"
---

# Tasks: Forestry.StanForD.Forwarding, what lies at which landing

**Input**: [plan.md](plan.md), [spec.md](spec.md), [research.md](research.md) R39-R52, [data-model.md](data-model.md),
[contracts/public-api.md](contracts/public-api.md), [contracts/forwarding-sample.md](contracts/forwarding-sample.md),
[quickstart.md](quickstart.md) and `.specify/memory/constitution.md` 3.1.0.

**Board**: no issue yet.

**Tests**: required (constitution C6). In every code phase: test shells first, one per acceptance scenario, edge case or
quickstart row; then a **test review gate**, where the developer reviews the shells before any code; then the code.
Shells may not compile until then.

- **Tests follow A4**: steps labelled `// Arrange`, `// Act`, `// Assert`; short fragments for behaviour, the masked
  samples (or `STANFORD_FPR_FOLDER`) for whole documents.
- **No real value in anything committed** (S1): fragments use made-up or masked values only.
- **Moves keep history**: `git mv` first, then change.
- **Member documentation** (FR-012): `<summary>` says what StanForD says, `<remarks>` how the Swedish market uses the
  field, with the source. StanForD's names are kept.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: can run in parallel (other files, nothing unfinished it depends on)
- **[Story]**: US1-US5 in the spec
- Paths are from the repository root. `StanForD/`, `Harvesting/` and `Forwarding/` stand for
  `sdk/stanford/Forestry.StanForD/`, `sdk/stanford/Forestry.StanForD.Harvesting/` and
  `sdk/stanford/Forestry.StanForD.Forwarding/`

## Not in this spec

Policies for industry practice (P6); uploading partial loads to Azure Data Explorer and the `papinet` and `forestry-ai`
identifications (R47); the empty units on Harvesting's `Log` (R50); publishing the package (FR-023).

A review of the event source `Forestry-StanForD` (developer, 2026-12-18). It has three warnings: a machine key that is
not a GUID, a missing contract number, and a missing value that StanForD requires. They cover what came up, not
everything. Perhaps events should follow from the policies a client chooses. It also decides what `StanForDContext`
offers for warning, today `WarnRequiredValueMissing`.

---

## Phase 1: Setup

- [x] T001 Developer agrees to the plan, R39-R52 (C7) (developer, 2026-12-18)
- [x] T002 Create the empty package, laid out as Harvesting (R39): `Forwarding/Directory.Build.props`, `Forwarding/src/Forestry.StanForD.Forwarding.csproj` referencing Forestry.StanForD and never Harvesting (A1), `Forwarding/test/Forestry.StanForD.Forwarding.Tests.csproj` with its `.runsettings` leaving out `Category=Performance`, `Forwarding/Forestry.StanForD.Forwarding.slnx`, `Forwarding/CHANGELOG.md` and a short `Forwarding/README.md`
- [x] T003 Add the package to CI (FR-023, R49): the build and pack lists in `.github/workflows/ci.yml`; the package choice and the folder `case` in `.github/workflows/release.yml`. Not `NUGET_ORG_PACKAGES`, which is changed in a pull request of its own when the package is ready to be public

**Checkpoint**: the empty package builds and packs.

---

## Phase 2: Foundational, what both messages share

**Purpose**: Forestry.StanForD gets what Forwarding needs. Every story waits for this.

- [x] T004 [P] Test shells in `StanForD/test/IdentificationCreateTests.cs`: 18-digit `long` keys keep every digit; `int` calls give the same text as before (FR-003, R41)
- [x] T005 [P] Test shells in `StanForD/test/CoordinateTests.cs`: `TryGetSigned` is positive north and east, negative south and west, and false for an unknown category (R43)
- [x] T006 [P] Test shells in `StanForD/test/StanForDOptionsTests.cs`: a second `AddStanForD` on the same options throws `InvalidOperationException`, saying to use one options object per message (R44)
- [x] T007 [P] Test shells in `StanForD/test/ObjectDefinitionTests.cs`: `StartDate` as written, with the machine's offset as the header's creation date (a metric gets it in UTC), `null` when missing (R40, R42)
- [x] T008 [P] Update the expected lists in `StanForD/test/PublicSurfaceTests.cs` and `Harvesting/test/PublicSurfaceTests.cs`: the four types change package (R43)
- [x] T009 **Test review gate**: the developer reviews T004-T008
- [x] T010 Move `UnmatchedOccurrence` (out of `Harvesting/src/HarvestingOptions.cs`) to `StanForD/src/UnmatchedOccurrence.cs`, `CoordinateReferenceSystem` to `StanForD/src/CoordinateReferenceSystem.cs`, and `Latitude` and `Longitude` (out of `Harvesting/src/Parts/StemMetricParts.cs`) to `StanForD/src/Parts/CoordinateParts.cs` with `TryGetSigned(out decimal)`; `Harvesting/src/Policies/StemPolicies.Latitude.cs` and `StemPolicies.Longitude.cs` use it (R43)
- [x] T011 [P] Add `Create(string, params ReadOnlySpan<long>)` to `StanForD/src/Identification.cs` (R41)
- [x] T012 [P] Add `StartDate` (`DateTimeOffset?`) to `StanForD/src/Dimensions/ObjectDefinition.cs` (R40)
- [x] T013 Make a second `AddStanForD` throw in `StanForD/src/StanForDOptionsExtensions.cs` (R44)
- [x] T014 Run all tests of Forestry.StanForD, Harvesting, Forestry.ADX.StanForD and `samples/stanford/`: only the lists of public types have changed, and every `Id` and value is the same (SC-006). Add any `using Forestry.StanForD;` that is now needed
- [x] T015 [P] Write the changes, the move as breaking, in `StanForD/CHANGELOG.md` and `Harvesting/CHANGELOG.md`, and the moved types in `StanForD/ARCHITECTURE.md`

**Checkpoint**: Harvesting gives exactly what it did before.

---

## Phase 3: User Story 1 - What has been put at which landing (Priority: P1) 🎯 MVP

**Goal**: a `PartialLoad` with its landing, delivery, object, amount and time, and an `Id` that is the same in every copy.

**Independent test**: a short document with one landing and two deliveries, and a later one repeating the loads and
adding one; copies removed by `Id`, then summed per landing and delivery.

### Tests for User Story 1

- [x] T016 [US1] Fragments `Forwarding/test/Fragments/MinimalForwarding.xml` and `MinimalForwardingNext.xml`, with `Fragments.cs`, as Harvesting's: one landing, two deliveries; the next repeats the loads and adds one. Also `TwoContracts.xml`: one trip to three landings on two objects and contracts. All three valid by the V4p1 schema
- [x] T017 [P] [US1] Test shells in `Forwarding/test/PartialLoadTests.cs`: scenarios 1 and 5; the contract found through the landing's object; volume under bark; units from the root element (R50); landings of different objects and contracts in one load; several landings for one object
- [x] T018 [P] [US1] Test shells in `Forwarding/test/IdentificationTests.cs`: scenarios 2 and 3; `Id` = `{MachineKey}_{LoadKey}_{PartialLoadKey}` (R47); two loads that both have a partial load 1 get different `Id`s; a replaced `MetricIdentification` sees every member
- [x] T019 [P] [US1] Test shells in `Forwarding/test/FailureTests.cs`: scenario 6; fails, naming it, when a machine key, load key, partial load key, unloading time or creation date is missing, or a landing, object, delivery or operator is undefined (FR-013); definitions after the loads fail as undefined; a partial load without its landing's or delivery's key, or a landing without its object's, fails too (S0)
- [x] T020 [P] [US1] Test shells in `Forwarding/test/ForwardingOptionsTests.cs`: the defaults (`Unmatched` Fail, `MachineKeyNotGuid` Ignore, `ContractNumberMissing` Warn, `OperatorMissing`, `LoadNumberMissing` and `MachineUserIDMissing` Fail), each reaction, and `AddForwarding` with `AddHarvesting` on one options object throwing (R44)
- [x] T021 [P] [US1] Test shells in `Forwarding/test/GroupingTests.cs`: the independent test above, and scenario 4, delivery key 3 for two `DeliveryInfo` values in two documents kept apart
- [x] T022 [P] [US1] Test shells in `Forwarding/test/TelemetryShapeTests.cs` and `PublicSurfaceTests.cs`: single values only (C0), no metric for a load, the public types in `contracts/public-api.md`
- [x] T023 [US1] **Test review gate**: the developer reviews T016-T022

### Implementation for User Story 1

- [x] T024 [P] [US1] Definitions that never come out, in `Forwarding/src/Dimensions/`: `ForwardedProduction` (units, R50), `ForwardedProductionHeader`, `LocationDefinition`, `DeliveryDefinition`, kept until the document ends, and `Load`, kept until its last partial load (R45)
- [x] T025 [P] [US1] `Forwarding/src/Metrics/PartialLoad.cs`: every member in `data-model.md` with its type, so later stories add no member; `LoadKey` and `LoadNumber` `long` (R41), optional numbers nullable (R42); the remarks on `DeliveryInfo` as written in `data-model.md`, and on `DeliveryKey` that it is safe within one document only (FR-006)
- [x] T026 [US1] Policies in `Forwarding/src/Policies/` that copy the landing's key, name, user id, info and road condition, the delivery, the object through the landing, the machine, the header and the units, failing as FR-013 says
- [x] T027 [US1] Volume under bark from `LoadVolume`, in `Forwarding/src/Parts/LoadParts.cs` and its policy (R46)
- [x] T028 [US1] `Forwarding/src/MetricIdentification.cs` with `PartialLoadId`, and its policy registered last (R47)
- [x] T029 [US1] `Forwarding/src/ForwardingOptions.cs` with `AddForwarding` for deserializing and serializing, as in `contracts/public-api.md`
- [x] T030 [US1] All US1 tests pass

**Checkpoint**: the landing question can be answered from code. The first version worth using.

---

## Phase 4: User Story 2 - Nothing filled in is not the same as nothing there (Priority: P1)

**Goal**: a missing value is `null` or empty, never 0, and every category has a member of its own.

**Independent test**: one fully described landing, and one with only its required elements.

### Tests for User Story 2

- [x] T031 [P] [US2] Test shells in `Forwarding/test/MissingTests.cs`: scenarios 1-4; a written 0 stays 0; no volume or weight at all leaves all `null`; free text is neither trimmed nor changed (FR-012); an empty element is missing, so a number is `null` and a required key or time fails (S0); fragment `DescribedAndBare.xml`
- [x] T032 [P] [US2] Test shells in `Forwarding/test/CategoryTests.cs`: scenarios 5 and 6; the five volume categories, weight at loading and unloading, logs and bundles, density in old and V4p1 documents; an unknown category fails naming it or is ignored, on no member (FR-014); the same category twice in one partial load fails (R46)
- [x] T033 [P] [US2] Test shells in `Forwarding/test/CoordinateTests.cs`: signed south and west, the reference system from the coordinates or, in version 4.1, the root element, and all `null` when the landing has none
- [x] T034 [P] [US2] Test shells in `Forwarding/test/RoundTripTests.cs`: JSON Lines writes a missing number as `null`, never 0 (FR-015)
- [x] T035 [US2] **Test review gate**: the developer reviews T031-T034

### Implementation for User Story 2

- [x] T036 [US2] The other volume categories, `LoadGreenMass` and `LoadNumberOfItems` in `Forwarding/src/Parts/LoadParts.cs` and their policies (R46)
- [x] T037 [P] [US2] `LocationCoordinates` in `Forwarding/src/Parts/LocationCoordinates.cs`, with the shared `Latitude` and `Longitude`, and its policy
- [x] T038 [P] [US2] `DeliveryEstimation` and `DeliveryDensity` in `Forwarding/src/Parts/DeliveryParts.cs`, texts as written (R51), and their policies
- [x] T039 [US2] Remarks on `RoadCondition` in `Forwarding/src/Metrics/PartialLoad.cs`: StanForD has no standard for it, and the Swedish road standard is probably what it is meant to hold (U1)
- [x] T040 [US2] Counts on the masked samples in `Forwarding/test/MaskedSamplesTests.cs`, with `STANFORD_FPR_FOLDER` in `Forwarding/test/RealDocuments.cs`: quickstart rows 1-4 and 13
- [x] T041 [US2] Memory test in `Forwarding/test/PerformanceTests.cs` (`Category=Performance`): 1 and 100 times as many loads, no more live memory (SC-007), with `Forwarding/test/Performance.runsettings` and the package in the performance list in `.github/workflows/ci.yml`
- [x] T042 [US2] All US1 and US2 tests pass, the performance test included

**Checkpoint**: all 217 samples are read, and missing is told from 0.

---

## Phase 5: User Story 3 - Is forwarding finished? (Priority: P2)

**Goal**: one `ObjectEnd` when the object has an end date, none when it does not.

**Independent test**: two documents of one object, only the second with an end date.

### Tests for User Story 3

- [x] T043 [US3] Test shells in `Forwarding/test/ObjectEndTests.cs`: scenarios 1-4, with an end date and no loads, and `ForwardEndDate` not used; a missing start date is `null`; one machine with object key 1 on two contracts gives the same `Id` twice with different contracts (R52); a harvester's document with an end date gives nothing; `ObjectEnd` in `TelemetryShapeTests.cs` and `PublicSurfaceTests.cs`
- [x] T044 [US3] Add to `Forwarding/test/MaskedSamplesTests.cs`: 5 ends on 5 contracts (SC-004)
- [x] T045 [US3] **Test review gate**: the developer reviews T043-T044

### Implementation for User Story 3

- [x] T046 [US3] `Forwarding/src/Metrics/ObjectEnd.cs`, read from the `EndDate` element, and its policy (R40). The documentation says that the name is ours, and that copies are removed by `Id` and contract number (R52)
- [x] T047 [US3] `ObjectEndId`, `{MachineKey}_{ObjectKey}`, in `Forwarding/src/MetricIdentification.cs`
- [x] T048 [US3] All tests so far pass

**Checkpoint**: "is it finished?" is whether a row exists.

---

## Phase 6: User Story 5 - The contractor's trips (Priority: P3)

**Goal**: trip, distance and operator on each partial load. Before US4, since the sample prints trips.

**Independent test**: one load of two partial loads; count trips and distance once per load key.

### Tests for User Story 5

- [x] T049 [US5] Test shells in `Forwarding/test/TripTests.cs`: scenario 1; a missing distance is `null`; an 18-digit load number; distance counted once per machine and load key; nothing is carried over from one load to the next
- [x] T050 [US5] **Test review gate**: the developer reviews T049

### Implementation for User Story 5

- [ ] T051 [US5] Load number, distance and operator in `Forwarding/src/Policies/`; the documentation of `DistanceFromLastUnloading` says it is the trip's and shows how to count it once (FR-009)
- [ ] T052 [US5] All tests so far pass

---

## Phase 7: User Story 4 - Try it on the samples (Priority: P2)

**Goal**: a newcomer sees what lies at each landing, and what is missing.

**Independent test**: follow the README on a clean checkout.

### Tests for User Story 4

- [ ] T053 [US4] Create `samples/stanford/forwarding/{src,test}/` with projects as Harvesting's, in `samples/stanford/Forestry.Samples.StanForD.slnx`
- [ ] T054 [US4] Test shells in `samples/stanford/forwarding/test/ForwardingSampleTests.cs`: the totals 217, 5,755, 371, 242 and 6; a block per landing with what is missing; StanForD's column names and the line explaining `DeliveryInfo`; copies of ends removed by `Id` and contract; the latest value that is not empty; exit code 1 naming a document that cannot be read
- [ ] T055 [US4] **Test review gate**: the developer reviews T054 and the printed text

### Implementation for User Story 4

- [ ] T056 [US4] The sample in `samples/stanford/forwarding/src/`, as in `contracts/forwarding-sample.md`
- [ ] T057 [US4] `Forwarding/README.md`: the landing question first; the warning about copies before any sum; how much is filled in, on six contracts; volumes as estimates (FR-017); the assortment code as an example of reading StanForD, Swedish use told from StanForD's words, what is not known (U1-U10) with a request to readers, and that industry policies may come later (FR-018, FR-012); why `ForwardEndDate` is not used; distance once per load key
- [ ] T058 [US4] Move the table of how often forwarders send documents from `StanForD/README.md` to `Forwarding/README.md`, with `samples/stanford/transfers/test/ReadmeTableTests.cs` following it (FR-019)
- [ ] T059 [P] [US4] Name the package and the sample in `samples/stanford/README.md`, `StanForD/README.md`, `StanForD/ARCHITECTURE.md` and the root `README.md`
- [ ] T060 [US4] All tests pass, and the README is followed on a clean checkout, within 5 minutes (SC-008)

**Checkpoint**: everything that needs nothing from outside the repository is done.

---

## Phase 8: User Story 4 - The masked samples keep the link to harvesting (R48)

**Goal**: `DeliveryInfo` and Harvesting's `ProductInfo` can be compared in the masked samples. **Needs the original
documents**, which are outside the repository.

- [ ] T061 [US4] Test shells in `samples/stanford/masking/test/MaskingTests.cs`: a `DeliveryInfo` the harvester on the same contract has as `ProductInfo` is kept; any other, or one used only on another contract, is masked as today (FR-021)
- [ ] T062 [US4] **Test review gate**: the developer reviews T061
- [ ] T063 [US4] The rule in `samples/stanford/masking/src/rules.json` and `MaskingRun.cs`
- [ ] T064 [US4] Mask the originals again into a folder outside the repository, and compare with today's samples: nothing but `DeliveryInfo` differs, 366 of 371 match (quickstart row 15), and the deny-list test passes
- [ ] T065 [US4] **The developer reviews the new samples** before they are copied to `samples/stanford/documents/` (S1)
- [ ] T066 [US4] Copy them in, and test the match per contract in `samples/stanford/forwarding/test/ForwardingSampleTests.cs` (SC-005)

---

## Phase 9: Polish

- [ ] T067 [P] `Forwarding/CHANGELOG.md`: what the first version has
- [ ] T068 Walk through every row and the documentation check in `quickstart.md`
- [ ] T069 Show the sample's output to someone who works with forest transport, and write their comments into "What we don't know" in `spec.md` (SC-009). The developer chooses whom to ask; it does not hold up the merge

---

## Phase 10: Harvesting - an empty element is a missing one (R53)

Found in US1, when Forwarding copied texts the same way. A commit of its own.

- [x] T070 Test shells in `Forestry.StanForD.Harvesting/test/EmptyElementTests.cs`: every copied text is empty, not `null`, in JSON Lines too; an empty or missing stem key, log key or creation date fails, naming it
- [x] T071 **Test review gate**: the developer reviews T070
- [x] T072 The fix in `Forestry.StanForD.Harvesting/src/Policies/`, and its changelog
- [x] T073 All Harvesting tests pass, and the masked samples give the same stems and logs as before, except `null` texts that are now empty

---

## Dependencies

```text
Setup ─▶ Foundational ─▶ US1 ─▶ US2 ─▶ US4 sample, READMEs ─▶ US4 masked samples ─▶ Polish
                          ├──▶ US3 ─▶ ─┤
                          └──▶ US5 ─▶ ─┘
```

- US2, US3 and US5 each need only US1. They are done in that order, since they share `MaskedSamplesTests.cs` and the
  policies' folder.
- The sample needs US2, US3 and US5: it prints missing facts, ends and trips.
- Phase 8 can wait, or be merged on its own, without holding up the rest.

## In parallel

- **Foundational**: T004-T008 (shells), then T011 and T012.
- **US1**: T017-T022 after T016, then T024 and T025.
- **US2**: T031-T034, then T037 and T038.

## How to deliver

1. Phases 1-3 are the first useful version: the landing question from code.
2. US2 makes it safe to trust. Nothing is released before it.
3. US3, US5, then the sample and the README.
4. The masked samples last.

Suggested: one pull request for phases 1-7, and one for phase 8.
