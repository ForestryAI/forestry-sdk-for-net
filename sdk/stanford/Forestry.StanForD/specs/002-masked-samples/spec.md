# Feature Specification: Masked StanForD samples

**Feature Branch**: `stanford-002-masked-samples`

**Created**: 2026-11-29

**Status**: Implemented (2026-11-30)

**Issue**: #155 is this spec's feature (it also records the StanForD constitution 1.1.0).

**Input**: User description: "StanForD spec 002 (#155): masked StanForD samples. samples/ at the repo
root beside eng/ with a README saying why; samples/stanford/ with documents/contract-x/{harvesting,
forwarding,harvesting-quality} (whole real contracts, mostly .gz plus one plain XML per message and
contract), masking/ (a tool reading a local staging folder outside the repo, one folder per contract
split by message, and writing masked documents), harvesting/ (a runnable sample deserializing the
masked Harvesting documents with AddHarvesting and writing stems and logs as JSON Lines with a cap on
telemetries, stopping at a stem boundary); forwarding/ and harvesting-quality/ samples later. Masking
goal: no device, actor, contract or geography identifiable (a forest owner must not recognise the
harvest) [... the element lists of #155 ...]. Kept: measurements, keys between definitions and
telemetries, species, products, prices, dates and times, XML structure and formatting. Consistent
across documents; repeatable. Optional trimming of unused optional space-heavy elements, the list
decided by the developer from real documents. A deny-list test refuses a sample holding a real value;
the developer reviews every sample. RealDocuments reads the committed masked samples when
STANFORD_HPR_FOLDER is not set, so end-to-end and round-trip tests run in CI; the samples build in CI.
READMEs point to the samples. Constitution 1.1.0 S1."

## Context

Forestry SDK for .NET starts with StanForD, but nobody looking at the repository can see a StanForD
document: the real ones hold personal and commercial data (operators, contracts, real estate,
coordinates) and are never committed, so the real-document tests only run where
`STANFORD_HPR_FOLDER` is set, on the developer's machine. This spec commits real contracts' documents,
masked so that no device, actor, contract or geography can be identified, and a sample that runs them
through the SDK to JSON Lines.

**Actors in this spec**:
- **Developer**: masks real documents into samples, reviews them before committing, and keeps the real
  values and mappings outside the repository.
- **Newcomer**: someone looking at the SDK (an architect, a possible user, a reader of the developer's
  LinkedIn posts) who wants to see what StanForD documents look like and what the SDK makes of them.

**Driving needs** (developer, 2026-11-27 to 2026-11-29): show what the SDK targets first; put
real-shaped documents in CI; give `Forestry.StanForD.Harvesting`, collections (#141) and partitions
(#147) realistic contracts and days to be designed against; use Forestry.Raindrop for real (#161).

## Clarifications

### Session 2026-11-29

- Q: How does masking move a harvest's coordinates? → A: Each forest object is shifted far away and
  rotated, by an offset and an angle from the local key; distances between stems stay true, but the
  shape no longer lines up with a map of the real land.
- Q: How do masked names and text values read? → A: Plain, numbered labels by kind (`Operator 3`,
  `Business 2`, `Object 1`, `Delivery 4`), e-mails at `example.com`, phone numbers in fictional ranges;
  obviously masked, and the same real value always gets the same label.
- Q: What does masking do with an element it has no rule for? → A: It refuses the whole document,
  naming the element; the developer adds the element to the kept, masked or removed list, then masks
  again.
- Q: Which elements does masking trim, and may samples stop being schema-valid? → A: Besides Sender's
  `Extension`, five definitions that have nothing to do with stem or log telemetries: `SpeciesGroupDefinition/Grades`, `SpeciesGroupDefinition/ButtEndProfileExtrapolation`, `ClassifiedProductDefinition/DiameterDefinition`, `ClassifiedProductDefinition/LengthDefinition` and `ClassifiedProductDefinition/ProductMatrixes`
  (developer, 2026-11-29). Four are required by the V4p1 schema, so the samples are not schema-valid; the
  samples' README says so. Trimming is done in the first masking run (US1), so US4 is merged into US1.

### Session 2026-11-30

- Q: Which masked documents are committed? → A: Only each message folder's smallest document, as
  plain XML (the tool's `--plain smallest`); the compressed whole contracts are ignored by git and stay
  on the developer's machine, where local runs still read them. The smallest gives the idea; fewer
  documents derived from real ones on GitHub (S1).

## What exists today

- **Staging, outside the repository**: a local folder on the developer's external disk, prepared 2026-11-28: 8 contracts,
  one folder each, split into `harvesting` (246 documents), `forwarding` (217) and
  `harvesting-quality` (52), unzipped StanForD 2010 XML. Real contract numbers name the folders; file
  names hold machine serials, document GUIDs, operator and place names and real-estate numbers.
- **`RealDocuments`** in the tests reads the `*.hpr`, `*.hpr.xml` and `*.hpr.gz` files of one flat
  folder named by `STANFORD_HPR_FOLDER`; tests marked `[RealDocumentFact]` are skipped without it. It
  does not look into subfolders.
- **Forestry.Raindrop 1.0.0-rc.1** is on nuget.org (#161), with digit-only identities.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Masked documents a newcomer can open (Priority: P1)

The developer runs the masking tool over chosen contracts in the staging folder; it writes masked
documents into the repository's samples, contract by contract and message by message. The developer
reviews them, the deny-list test passes, and they are committed. A newcomer opens one plain XML
document per message and contract and sees a real Harvesting, Forwarding or quality-control document,
with nothing that identifies a device, an actor, a contract or a place.

**Why this priority**: It is the feature: without masked documents nothing else can be shown or
tested.

**Independent Test**: Mask the chosen contracts; every identifying value is replaced, every kept value
is unchanged, and the deny-list test finds no real value in any sample.

**Acceptance Scenarios**:

1. **Given** a contract in the staging folder, **When** it is masked, **Then** the samples hold one
   folder per contract with a masked name, split by message, each document compressed, plus one plain
   XML document per message.
2. **Given** a masked document, **When** compared with its original, **Then** every identifying value
   (contracts, actors, devices, places, sessions, geography, file names; FR-004 to FR-010) differs, and
   every kept value (measurements, keys, species, products, prices, dates and times, structure; FR-011)
   is equal.
3. **Given** two documents of one contract, **When** masked, **Then** a real value shared by both (the
   contract number, an operator, the stem repeated from the previous document) masks to the same value
   in both.
4. **Given** the same staging folder and the same local keys, **When** masked again, **Then** the
   samples are the same files.
5. **Given** a sample holding a real value from the local deny list, **When** the deny-list test runs,
   **Then** it fails, naming the file and the value's kind (never the value itself).
6. **Given** the masked coordinates of one object, **When** compared with the originals, **Then** the
   distances between stems are unchanged, but they lie far from the real forest and turned, so the
   harvest's shape no longer lines up with a map of the real land.
7. **Given** a Harvesting document, **When** masked, **Then** Sender's `Extension` elements and the five
   trimmed definitions (FR-022) are gone, and the document deserializes to the same stems and logs as
   its original.

---

### User Story 2 - The real-document tests run in CI (Priority: P1)

The StanForD tests that need real documents (end-to-end, the round trip to JSON Lines) read the
committed masked Harvesting samples when `STANFORD_HPR_FOLDER` is not set, so they run on every pull
request instead of being skipped.

**Why this priority**: It turns tests that only ran on the developer's machine into checks on every
change.

**Independent Test**: With `STANFORD_HPR_FOLDER` unset, the real-document tests run (not skipped)
over every committed masked Harvesting document and pass.

**Acceptance Scenarios**:

1. **Given** no `STANFORD_HPR_FOLDER`, **When** the StanForD tests run, **Then** the real-document
   tests read the masked Harvesting samples of every contract and pass.
2. **Given** `STANFORD_HPR_FOLDER` set, **When** the tests run, **Then** they read that folder, as
   today.
3. **Given** the masked samples, **When** deserialized and written as JSON Lines, **Then** the stems
   and logs are as many, and their measurements as equal, as from the originals.

---

### User Story 3 - A Harvesting sample to JSON Lines (Priority: P2)

A newcomer runs the Harvesting sample: it reads the masked Harvesting documents of the samples with
`AddHarvesting()`, writes stems and logs as JSON Lines, one file per telemetry type, up to a cap on
telemetries, and says how many it wrote.

**Why this priority**: It shows the SDK working end to end on real-shaped data; it needs US1's
documents.

**Independent Test**: `dotnet run` in the sample's folder writes stem and log JSON Lines files, as
many lines as the cap allows, the last stem's logs included.

**Acceptance Scenarios**:

1. **Given** the samples, **When** the sample runs with its default cap, **Then** it writes
   `stems.jsonl` and `logs.jsonl` with at most the cap's telemetries in all, and prints the counts.
2. **Given** the cap is reached in the middle of a stem's logs, **When** it stops, **Then** it stops
   at a stem boundary: no log is written without its stem, no stem without its logs.
3. **Given** a chosen cap or contract on the command line, **When** it runs, **Then** it uses them.
4. **Given** CI, **When** a pull request runs, **Then** the sample builds and runs with a small cap.

---

### User Story 4 - Smaller samples by trimming unused elements (merged into US1)

Merged into US1 (clarified 2026-11-29): the trimming list is known, so the first masking run trims; see
FR-022 and US1's acceptance scenario 7.

### Edge Cases

- **An element the masking has no rule for** (clarified 2026-11-29): masking refuses the whole
  document, naming the element, rather than copying it through unmasked or dropping it; the developer
  adds the element to the kept, masked or removed list and masks again (an allow-list of elements, not a
  deny-list).
- **A value that appears both in an identifying and a kept element** (e.g. a contract number inside a
  free-text name): the deny-list test catches it in any element.
- **A real value in a file or folder name**: names are masked too; the deny-list test also reads names.
- **Real values that are common words or numbers** (a short user id like `1`): the deny list holds only
  values long or distinctive enough to identify, so it does not fail on chance matches.
- **The local keys or mapping are lost**: masking again gives different masked values; the committed
  samples stay valid, but new documents of the same contract would not match them.
- **Masked contract numbers**: 8 digits from Raindrop with an epoch near the masking run (Raindrop
  README); kept in the local mapping so a rerun gives the same numbers.
- **A document that fails to deserialize**: masking keeps going and reports it; it is not committed.
- **Quality-control documents' other root** (`HarvestingQualityControl`, without the namespace
  declaration first): masked like the others.

## Requirements *(mandatory)*

### Functional Requirements

**Samples layout**

- **FR-001**: The repository MUST have `samples/` beside `eng/` and `sdk/`, with a README saying why:
  runnable examples of what the SDK is for, apart from the packages, never shipped.
- **FR-002**: `samples/stanford/` MUST hold `documents/<masked contract>/{harvesting, forwarding,
  harvesting-quality}/`, the masking tool (`masking/`), the Harvesting sample (`harvesting/`) and a
  README on StanForD, its messages, and how the samples were masked and trimmed.
- **FR-003**: Masking MUST write each contract's documents compressed, plus one plain XML document per
  message to open and read, the smallest (the tool's `--plain none` leaves it out). Only the plain XML
  documents are committed; the compressed ones are ignored by git and stay local (clarified
  2026-11-30). A few whole contracts to start, covering all three messages between them.

**Masking**

- **FR-004**: Contract numbers MUST be replaced by 8-digit Forestry.Raindrop identities, one per real
  contract, kept in a local mapping outside the repository.
- **FR-005**: Contract and object names and user ids, sub-object names and user ids, and real-estate
  ids MUST be replaced.
- **FR-006**: Actors MUST be replaced: names, e-mail, phone, fax, addresses (street, city, province,
  country), business ids and names, operator user ids, teams, districts, forest owners, auditing
  organisations, measurers.
- **FR-007**: Devices MUST be replaced: machine keys, machine owner and user ids, caliper and head ids;
  makes and models are kept.
- **FR-008**: Places and sessions MUST be replaced: location and delivery names and user ids, session
  ids.
- **FR-009**: Geography MUST be moved per forest object: latitude, longitude and location
  coordinates shifted far away and rotated, by an offset and an angle from the local key (the same for
  every document of the object); altitude shifted. Distances between stems stay true; the real place,
  and the shape's orientation on the real land, do not.
- **FR-010**: Sender's `Extension` elements MUST be removed; file and folder names MUST be masked,
  keeping only the message and the date and time.
- **FR-011**: Everything else MUST be kept as it is: measurements, keys between definitions and
  telemetries, species, products, prices, dates and times, and the XML structure and formatting outside
  masked text.
- **FR-012**: Masking MUST be consistent (the same real value masks to the same value in every document)
  and keep each value's kind (digits stay digits, a GUID a GUID, an e-mail an e-mail). Names and other
  text values become numbered labels by kind (`Operator 3`, `Business 2`, `Object 1`, `Delivery 4`), e-mail
  addresses `<label>@example.com`, phone numbers fictional, so a masked sample is obviously masked.
- **FR-013**: Masking MUST be repeatable: the same staging folder and local keys give the same samples.
- **FR-014**: Masking MUST copy only elements on its kept, masked or removed lists, and refuse the whole
  document when it meets any other element, naming it, so nothing unreviewed reaches a sample.
- **FR-015**: The masking tool MUST read only from the staging folder outside the repository and write
  only masked documents into the samples; real documents never enter the working tree (S1).

**Checks**

- **FR-016**: A deny-list test MUST fail when any sample's content or name holds a value from the local
  deny list (the real values, kept outside the repository), naming the file and the value's kind, never
  the value. It is skipped where the deny list is absent (CI).
- **FR-017**: The developer MUST review every sample before it is committed (S1).

**Tests and the Harvesting sample**

- **FR-018**: `RealDocuments` MUST read the committed masked Harvesting samples, every contract's
  `harvesting/` folder, when `STANFORD_HPR_FOLDER` is not set, and that folder when it is.
- **FR-019**: The Harvesting sample MUST deserialize the masked Harvesting documents with
  `AddHarvesting()` and write stems and logs as JSON Lines, one file per type, up to a cap on
  telemetries (a default and an option), stopping at a stem boundary.
- **FR-020**: The samples MUST build in CI, and the Harvesting sample run with a small cap.
- **FR-021**: The masking tool MUST reference Forestry.Raindrop from nuget.org (1.0.0-rc.1), as others
  would.

**Trimming**

- **FR-022**: Masking MUST also remove five definitions that have nothing to do with stem or log
  telemetries: `SpeciesGroupDefinition/Grades`, `SpeciesGroupDefinition/ButtEndProfileExtrapolation`, `ClassifiedProductDefinition/DiameterDefinition`, `ClassifiedProductDefinition/LengthDefinition` and `ClassifiedProductDefinition/ProductMatrixes`, as `remove` rules in the configuration. Four of them are required by the
  V4p1 schema, so the samples are not schema-valid StanForD documents; the samples' README lists what
  was removed and says so. Stems and logs deserialize as from the originals.

**Documentation**

- **FR-023**: Forestry.StanForD's README and the SDK README MUST point to `samples/stanford/` and show a
  few lines of the JSON Lines the sample writes.

### Key Entities

- **Staging folder**: the real documents, outside the repository, one folder per contract split by
  message.
- **Local keys**: what makes masking consistent and repeatable: the contract mapping (real → Raindrop)
  and the key for every other masked value; outside the repository, never committed.
- **Deny list**: the real values the deny-list test looks for; outside the repository.
- **Masked sample**: a masked document under `samples/stanford/documents/`.
- **Trimming list**: the five definitions removed besides `Extension` (FR-022), chosen by the developer.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: No sample holds a real identifying value: the deny-list test passes over every committed
  sample, and the developer's review finds none.
- **SC-002**: A newcomer can open a masked Harvesting, Forwarding and quality-control document of one
  contract within a minute of cloning the repository.
- **SC-003**: The real-document tests run in CI on every pull request over the masked Harvesting
  samples, instead of being skipped, and pass.
- **SC-004**: The masked Harvesting samples give the same number of stems and logs, with equal
  measurements, as their originals.
- **SC-005**: The Harvesting sample writes JSON Lines from the samples in one command, ending at a stem
  boundary.
- **SC-006**: The committed samples stay small enough for a repository: a few megabytes in all to start.

## Assumptions

- **Contracts to start**: all eight of the staging folder's contracts were masked and committed
  (developer, 2026-11-30): 19 plain XML documents, about 4 MB, one Harvesting document of 3.2 MB
  because that contract has no smaller one. Planned first: two contracts together
  covering all three messages (for example one with about 11 Harvesting, 7 Forwarding and 2
  quality-control documents, and one with about 36 Harvesting and 28 Forwarding), about 4 MB
  compressed before trimming; more added later by the same masking. Real contract numbers name the
  staging folders and never leave them: specs, issues, commits and samples refer to contracts only by
  their masked names.
- **Trimming**: the developer's five definitions (FR-022), trimmed from the first masking run; more can be
  added to the configuration later.
- **Reading Forwarding and quality-control documents** is a later feature; only their masked documents
  come now.
- **The local keys, mapping and deny list** live beside the staging folder, on the developer's disk, backed
  up by the developer.
- **The samples' CI** is the eng silo's (constitution A0), a matrix entry like a package's.
