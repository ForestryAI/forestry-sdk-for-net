---

description: "Task list for masked StanForD samples (spec 002)"
---

# Tasks: Masked StanForD samples

**Input**: Design documents from `specs/002-masked-samples/` (plan.md, spec.md, research.md R10-R21 and
R11a, data-model.md, contracts/masking-tool.md, contracts/harvesting-sample.md, quickstart.md) and
`.specify/memory/constitution.md` 1.1.0.

**Prerequisites**: R10-R21 confirmed by the developer (C7, T001).

**Board**: feature #155.

**Tests**: Required (constitution C6). In every code story: test shells first, one per acceptance
scenario or quickstart row; then a **test review gate** (the developer reviews the shells before any
code); then implementation. A story's shells may not compile until its implementation.

- **Tests follow A4**: steps labelled `// Arrange`, `// Act`, `// Assert`; masking tests read
  handwritten fragments in `samples/stanford/masking/test/Fragments/` (no real data).
- **No real value in anything committed** (S1): staging contract folders are named only on the masking
  tool's command line; tests, specs, commits and issues use masked names only. Before any commit that
  adds samples, the deny-list test passes locally (T020).

**Organization**: Setup, then US1 (P1, masked and trimmed documents), US2 (P1, real-document tests in CI,
needs US1's samples), US3 (P2, the Harvesting sample, needs US1), then Polish. US4 (trimming) is merged into
US1.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: The user story the task belongs to (US1-US3)
- Paths are relative to the repository root

## Not in this spec

Reading Forwarding or quality-control documents and their samples; recursive search for files (R11a);
more contracts than the first two.

---

## Phase 1: Setup

- [x] T001 Developer confirms R10-R21 and R11a (C7); any change goes into research.md and the contracts first (developer, 2026-11-29: confirmed, R10-R22 with R11a)
- [x] T002 [P] `samples/README.md` (why samples exist: runnable examples of what the SDK is for, apart from the packages, never shipped; FR-001) and `samples/Directory.Build.props` importing the root `Directory.Build.props`, without `IsShippingLibrary` (R10) (2026-11-29: done)
- [x] T003 [P] Projects (R10): `samples/stanford/masking/src/Forestry.Samples.StanForD.Masking.csproj` (console, `net10.0`, `PackageReference` Forestry.Raindrop), `samples/stanford/masking/test/Forestry.Samples.StanForD.Masking.Tests.csproj`, `samples/stanford/harvesting/src/Forestry.Samples.StanForD.Harvesting.csproj` (console; project references to Forestry.StanForD, Forestry.Serialization.Xml, Forestry.Serialization.JsonLines), `samples/stanford/harvesting/test/Forestry.Samples.StanForD.Harvesting.Tests.csproj`, and `samples/stanford/Forestry.Samples.StanForD.slnx` holding all four; each test project with a `.runsettings` as the packages have (2026-11-29: done; programs are placeholders until their stories, `rules.json` an empty list)
- [x] T004 [P] `<PackageVersion Include="Forestry.Raindrop" Version="1.0.0-rc.1" />` in `eng/packaging/Directory.Packages.props` (R20) (2026-11-29: done)
- [x] T005 [P] `build-test` entry `Forestry.Samples.StanForD` with `samples/stanford/Forestry.Samples.StanForD.slnx` in `.github/workflows/ci.yml` (R18); `samples/stanford/harvesting/out/` in `.gitignore` (2026-11-29: done)
- [x] T006 `dotnet build samples/stanford/Forestry.Samples.StanForD.slnx` passes with empty programs (2026-11-29: build and `dotnet test` pass, 0 warnings; the test projects hold no tests yet)

---

## Phase 2: User Story 1 - Masked documents a newcomer can open (Priority: P1) 🎯 MVP

**Goal**: the masking tool, its rules and tests, the deny-list test, and the first two contracts masked
and committed (R11-R17, R11a, R21).

**Independent Test**: masking tests over fragments pass; the chosen contracts mask with exit code 0; the
deny-list test passes; the developer's review finds nothing identifying (quickstart 1-6).

### Test shells for User Story 1 ⚠️

- [x] T007 [P] [US1] Fragments in `samples/stanford/masking/test/Fragments/`: `Harvesting.xml` (a header with contract, object, sub-object, real-estate ids; contact information with names, e-mail, phone, address, business; machine with key, owner and user ids; an operator; a species group with `Grades` and `ButtEndProfileExtrapolation`; a product with `ClassifiedProductDefinition` holding `DiameterDefinition`, `LengthDefinition` and `ProductMatrixes`; two stems with coordinates and logs; an `Extension`), `HarvestingNext.xml` (the same contract, operator and machine, one more stem), `Forwarding.xml` (forest owner, location and delivery names, location coordinates, session id), `QualityControl.xml` (a `HarvestingQualityControl` root with measurer, caliper and head ids), `Unknown.xml` (an element without a rule); handwritten, no real values (2026-11-29: done; phone and fax numbers in Sweden's ranges for fiction; checked against the staging folder's real values: none)
- [x] T008 [P] [US1] Masking kinds in `samples/stanford/masking/test/MaskingTests.cs` (US1-2, FR-004 to FR-012, quickstart 1): each kind of R13 masked and of its kind (8 digits for the contract; `Operator 1` style labels; same-length digits; a GUID; `…@example.com`; a phone in the fiction range); every kept value (measurements, keys, species, products, prices, dates) byte for byte equal; `Extension` and the five trimmed definitions removed (US1-7, FR-022), and the masked fragment deserializing to the same stems and logs as the original (2026-11-29: labels by element kind, e.g. `FirstName 1`, `Business 2`, `RealEstate 1`; ids like `op-0002` or `CAL-55021` keep their shape and length (letters for letters, digits for digits); the deserialization check compares stems' DBH and logs' machine volume and length)
- [x] T009 [P] [US1] Consistency and repeatability in `MaskingTests.cs` (US1-3, US1-4, FR-012, FR-013, quickstart 2): the contract, operator and machine of `Harvesting.xml` and `HarvestingNext.xml` mask to the same values; masking both again with the saved mapping gives identical bytes; a second run adds nothing to the mapping (2026-11-29: also the contract the same in Harvesting and Forwarding, and the lines and indentation kept)
- [x] T010 [P] [US1] Refusals in `MaskingTests.cs` (FR-014, FR-015, quickstart 3): `Unknown.xml` refused, naming the element and its path, nothing written; an output folder inside the staging folder refused; a staging folder inside the repository refused (2026-11-29: the refusal's message names the element and path, never its value)
- [x] T011 [P] [US1] Geography in `samples/stanford/masking/test/GeographyTests.cs` (US1-6, FR-009, R14, quickstart 4): distances between the two stems within 0.5 m of the originals'; masked positions in the target area (45-55°N, 20-35°W) and more than 1,000 km from the originals; the bearing between them turned by the object's angle; decimals kept; the same transform for the object in `HarvestingNext.xml` (2026-11-29: longitudes become West, so `longitudeCategory` follows the move; coordinates read signed by their category)
- [x] T012 [P] [US1] Layout and names in `samples/stanford/masking/test/LayoutTests.cs` (US1-1, FR-002, FR-003, FR-010, R11a, R15): a staging folder built in a temporary directory from the fragments: `<masked contract>/<message>/<yyyy-MM-dd-HHmm>.<ext>.gz` and one plain XML per message; a file in a deeper folder ignored; a file of the wrong message reported, not masked (2026-11-29: also the mapping written at the top of the staging folder, and the plain XML equal to its .gz)
- [x] T013 [P] [US1] The deny-list test in `samples/stanford/masking/test/DenyListTests.cs` (US1-5, FR-016, R16, quickstart 6): `[DenyListFact]` skipped without `STANFORD_STAGING_FOLDER`; with it, every file and name under `samples/stanford/documents/` (unzipped) holds none of the mapping's real values of 6 characters or more; plus a test over a temporary folder with a planted value: it fails naming the file and the kind, and its message holds no value (2026-11-29: `[DenyListFact]` in `test/Fixtures/`; also a value inside a .gz and in a file name; a 4-character name not on the list. The shells compile against a stub of the planned types (`MaskingRules`, `MaskingMap`, `DocumentMasker`, `MaskingRefusedException`, `MaskingRun`, `MaskingSummary`, `DenyList`, `DenyListHit`), removed again)

### Review gate

- [x] T014 [US1] **Test review gate**: the developer reviews T007-T013 on the board (#155) before T015 (C6)

### Implementation for User Story 1

- [x] T015 [US1] Rules in `samples/stanford/masking/src/rules.json` (R12): every element and attribute of the three messages' V4p1 schemas met in the fragments and in a dry run over the staging folder (T019), each `keep`, `remove` or a kind, with a note; the five trimmed definitions as `remove` (R22)
- [x] T016 [US1] Mapping in `samples/stanford/masking/src/Mapping.cs` (R11, data model): load and save `<staging>/mapping.json`; per kind, real value → mask, created on first use (labels numbered, digits and GUIDs random, contract numbers from a Raindrop `IdentityFactory` with digits, length 8, epoch an hour before the run, 12 hours, 1,000 per second); per object, the transform
- [x] T017 [US1] Masking in `samples/stanford/masking/src/Masker.cs` (R12-R15): `XDocument` with whitespace kept; walk every element and attribute; apply its rule, refusing the document on one without a rule; coordinates through `Geography.cs` (R14); names by creation time
- [x] T018 [US1] Command line in `samples/stanford/masking/src/Program.cs` (contract): `--staging`, `--contracts`, `--output`; fixed-depth reading (R11a); the refusals; the summary and exit code
- [x] T019 [US1] Run the masking tests: T008-T013 pass; then the developer runs the tool on the two chosen contracts (`--contracts` named on the command line only), adding rules for elements it reports (T015) until exit code 0
- [x] T020 [US1] Deny-list test locally with `STANFORD_STAGING_FOLDER` set: passes over every sample (SC-001)
- [x] T021 [US1] **Sample review gate** (S1): the developer opens the plain XML documents and a few unzipped ones per message, and confirms nothing identifies a device, actor, contract or place before the samples are committed; size checked (SC-006, quickstart 10)
- [x] T022 [US1] `samples/stanford/README.md` (FR-002): StanForD and its three messages, the layout, what was masked and how (kinds, geography on open water, labels), what was kept, what was trimmed (`Extension` and the five definitions, R22) and that the samples are therefore not schema-valid StanForD documents, and that real documents never enter the repository; that only the smallest document per message is committed as plain XML, the `.gz` whole contracts staying local (clarified 2026-11-30); the masking tool's options (`--staging`, `--contracts`, `--output`, `--plain`, `--check`); and `mapping.json`, what it holds and that it stays in the staging folder

**Checkpoint**: masked documents of two contracts committed.

---

## Phase 3: User Story 2 - The real-document tests run in CI (Priority: P1)

**Goal**: `RealDocuments` reads the committed samples (R18).

**Independent Test**: without `STANFORD_HPR_FOLDER`, the real-document tests run over the samples and
pass (quickstart 7, 8).

### Test shells for User Story 2 ⚠️

- [x] T023 [P] [US2] In `sdk/stanford/Forestry.StanForD/test/RealDocumentsTests.cs` (US2-1, US2-2, FR-018, R11a): without `STANFORD_HPR_FOLDER`, `RealDocuments.Read()` returns every `samples/stanford/documents/*/harvesting/*.hpr.gz` and `*.hpr.xml`, an `.xml` only when no `.gz` twin of the same name is there (locally both exist; committed only the `.xml`, clarified 2026-11-30), and nothing from `forwarding` or deeper folders; with it set to a temporary folder, only that folder's files
- [x] T024 [P] [US2] Masked against original in `sdk/stanford/Forestry.StanForD/test/MaskedSamplesTests.cs` (US2-3, SC-004), a `[RealDocumentFact]` needing both `STANFORD_HPR_FOLDER` (the originals) and the samples: per document, the same number of stems and logs, and equal measurements (volumes, diameters, lengths)

### Review gate

- [x] T025 [US2] **Test review gate**: the developer reviews T023-T024 before T026 (C6)

### Implementation for User Story 2

- [x] T026 [US2] `sdk/stanford/Forestry.StanForD/test/RealDocuments.cs` (R18): the samples' folders when `STANFORD_HPR_FOLDER` is unset, found by walking up from the test assembly to the folder holding `samples/`; `[RealDocumentFact]` skips only when neither has documents
- [ ] T027 [US2] Run `dotnet test sdk/stanford/Forestry.StanForD/Forestry.StanForD.slnx` without and with `STANFORD_HPR_FOLDER`: the real-document tests run and pass (SC-003)

---

## Phase 4: User Story 3 - A Harvesting sample to JSON Lines (Priority: P2)

**Goal**: the Harvesting sample (R19, contract).

**Independent Test**: `dotnet run -- --cap 100` writes at most 100 lines, ending at a stem boundary
(quickstart 9).

### Test shells for User Story 3 ⚠️

- [ ] T028 [P] [US3] In `samples/stanford/harvesting/test/HarvestingSampleTests.cs` (US3-1 to US3-4, FR-019, FR-020): run the sample's entry with `--cap 100 --output <temporary>`: `stems.jsonl` and `logs.jsonl`, together at most 100 lines; every log's stem key among the written stems and every written stem's logs all written; `--contract` limits to one masked contract; the counts printed; exit code 1 without documents

### Review gate

- [ ] T029 [US3] **Test review gate**: the developer reviews T028 before T030 (C6)

### Implementation for User Story 3

- [ ] T030 [US3] `samples/stanford/harvesting/src/Program.cs` (R19, contract): options; fixed-depth reading of the masked Harvesting documents, oldest first; logs held until their stem completes; a stem and its logs written together only under the cap; the summary
- [ ] T031 [US3] Run the samples' tests: T028 passes; `dotnet run --project samples/stanford/harvesting/src` with the default cap prints its counts

---

## Phase 5: User Story 4 - Trimming (merged into US1)

Merged into US1 (clarified 2026-11-29): the trimming list is known, so T007, T008, T015 and T022 cover it.

---

## Phase 5: Polish & Cross-Cutting Concerns

- [ ] T032 [P] `sdk/stanford/Forestry.StanForD/README.md` and the root `README.md` (FR-023): point to `samples/stanford/`, with a few lines of the JSON Lines the sample writes (from a masked sample)
- [ ] T033 Validate `quickstart.md` end to end; tick `checklists/requirements.md`; spec status Implemented; #155's checklist synced; reminder: add `build-test (Forestry.Samples.StanForD)` to the main ruleset's required checks
- [ ] T034 Pull request to `main` (the developer merges); then #161's `1.0.0` once nothing in Raindrop had to change

---

## Dependencies & Execution Order

- **Setup**: T001 first; T002-T005 in parallel; T006 after them.
- **US1**: shells → gate → T015-T018 → T019 (the developer's run) → T020 → T021 (the developer's review)
  → T022. Nothing with masked documents is committed before T020 and T021.
- **US2** and **US3**: after US1's samples are committed; independent of each other.
- **Polish**: after US2 and US3.

## Parallel Opportunities

- T002-T005; T007-T013 (separate files, or separate tests); after US1, US2 and US3 together.

## Implementation Strategy

US1 alone gives the repository its masked, trimmed documents; US2 puts them to work in CI; US3 shows the
SDK on them.

## Notes

- `tasks.md` is the truth (G0); #155's checklist mirrors it.
- Never name a staging contract folder, or copy a real value, into anything committed (S1).
