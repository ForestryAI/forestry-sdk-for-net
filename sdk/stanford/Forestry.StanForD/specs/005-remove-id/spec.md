# Feature Specification: Metrics without an `Id`

**Feature Branch**: `stanford-005-remove-id`

**Created**: 2026-12-29

**Status**: Implemented 2026-12-29, not released (R61)

**Issue**: not created yet

**Input**: User description (2026-12-28): "Regarding the "Id" member, I just don't see the usage. Members that define an
identification are only used either by a curious user or when writing to a resource AT LEAST right now. So the Id member
can be removed." Then (2026-12-29): an interpretation is used only when writing to storage that a resource uses, and
Forestry AI's could be the default, since it eliminates known problems with StanForD's and papiNet's.

## Context

Every metric (stem, log, partial load, object end) has an `Id`: a text joining some of its other members, such as
`{MachineKey}_{StemKey}`. Which members are joined depends on whose interpretation is chosen while reading.

Three things are wrong with it:

- **It adds nothing.** Every value in it is already a member of the metric, and so are the values of the fingerprint
  that tells a reused key.
- **Nothing uses it.** Writing finds duplicates by the members, not by `Id`, and the Kusto functions group by named
  columns. Only the forwarding sample, examples in the READMEs and our own tests read it.
- **It asks for a choice too early.** Reading must choose an interpretation, though only writing needs one. The two
  choices must then be kept the same, and today choosing one for writing silently replaces other reading options the user
  has set.

This spec removes `Id` and everything that only exists to build it. Reading gives the members. Writing chooses the
interpretation, with Forestry AI's as the default, as today.

| Interpretation | A stem | A log | A partial load | An object end |
|---|---|---|---|---|
| StanForD | `MachineKey`, `StemKey` | and `LogKey` | `MachineKey`, `LoadKey`, `PartialLoadKey` | `MachineKey`, `ObjectKey` |
| papiNet | `MachineKey`, `ObjectKey`, `StemKey` | and `LogKey` | none today | none today |
| Forestry AI | `OperationalContractNumber`, `MachineUserID`, `StemKey` | and `LogKey` | `OperationalContractNumber`, `MachineUserID`, `LoadKey`, `PartialLoadKey` | `OperationalContractNumber`, `MachineUserID`, `ObjectKey`, `EndDate` |

Forestry AI's also has a fingerprint, to tell a duplicate from a new metric under a reused key: `StemNumber`, `DBH` and
`ButtLogLength` for a stem, and `ObjectKey`, `LocationKey`, `DeliveryKey` and `UnloadingTime` for a partial load.

The words are those of `doc/Terms.md`, and the rule is constitution C1 (4.0.0).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Read metrics without choosing an interpretation (Priority: P1)

A developer reads stems, logs, partial loads and object ends. Each has the members that identify it, whichever
interpretation is used later. There is no `Id`, and no setting for one.

**Why this priority**: It is the change itself. The other stories follow from it.

**Independent Test**: Read the masked samples and compare every member with what was read before.

**Acceptance Scenarios**:

1. **Given** a Harvesting document, **When** it is read, **Then** each stem and log has every member of the three
   interpretations above, and no `Id`.
2. **Given** a Forwarding document, **When** it is read, **Then** each partial load and object end has every member of
   StanForD's and Forestry AI's interpretations, and no `Id`.
3. **Given** documents from two machines with equal keys, **When** they are read, **Then** their metrics can be told
   apart by the members of each interpretation.
4. **Given** a document without a machine key, or with an empty one, **When** it is read, **Then** it still fails and
   names what is missing.

---

### User Story 2 - Choose the interpretation when writing (Priority: P1)

A data engineer uploads documents to Azure Data Explorer. Forestry AI's interpretation is used unless another is
chosen. The choice decides which metrics are duplicates, and nothing else.

**Why this priority**: The choice must keep working once it has no reading side.

**Independent Test**: Upload the same documents before and after the change, with each interpretation, and compare what
is stored and what is left out.

**Acceptance Scenarios**:

1. **Given** no choice, **When** documents are uploaded, **Then** Forestry AI's interpretation is used.
2. **Given** any of the interpretations, **When** the same documents are uploaded before and after the change, **Then**
   the same metrics are stored and the same duplicates are left out.
3. **Given** a user who set a reading option, such as ignoring unmatched measurements, **When** they then choose an
   interpretation, **Then** the reading option is kept.

---

### User Story 3 - Query and compare metrics by named members (Priority: P2)

An analyst, or a developer following a sample, finds duplicates by the members that identify a metric, and can see which
those are.

**Why this priority**: The examples are what people copy, and they must not name a member that is gone.

**Independent Test**: Run the samples and compare the printed text; run the documentation's tests.

**Acceptance Scenarios**:

1. **Given** the forwarding sample, **When** it is run on the masked documents, **Then** it prints the same loads,
   volumes and finished objects as before.
2. **Given** the table definitions, **When** they are created, **Then** they have no `Id` column, and the functions give
   the same counts as before.
3. **Given** the READMEs, **When** a reader looks for how to leave out duplicates, **Then** every example names the
   members it uses.

### Edge Cases

- **A machine that starts its keys again**: only Forestry AI's interpretation can show it, by the fingerprint. The
  members are on the metric whichever interpretation is chosen.
- **Machines that give every object the same key**: StanForD's interpretation takes the next object's end for a
  duplicate. This is a known limit, unchanged; the sample and README add the contract number, as today.
- **No contract number**: StanForD makes it optional, but Forestry AI's interpretation needs it. Reading still accepts
  such a metric. Writing it handles it as today.
- **Files written before this change**: they hold an `Id`. A table without that column ignores it.

## Requirements *(mandatory)*

### Functional Requirements

**Reading**

- **FR-001**: `Id` MUST be removed from `Metric`, and so from `Stem`, `Log`, `PartialLoad` and `ObjectEnd`.
- **FR-002**: `MetricIdentification` MUST be removed from both message packages, with its setting in `HarvestingOptions`
  and `ForwardingOptions` and the policies that set `Id`.
- **FR-003**: `Identification` (`Create` and `Delimiter`) MUST be removed from Forestry.StanForD, since it only builds
  `Id`s.
- **FR-004**: Every member in the Context's table, and of the fingerprints, MUST stay a member of its own with the same
  value as before.
- **FR-005**: `Metric` MUST stay as the base class of what is written, without members of its own.
- **FR-006**: A document without a machine key MUST still fail, naming what is missing.

**Writing**

- **FR-007**: Forestry.ADX.StanForD's interpretations MUST decide only which metrics are duplicates.
- **FR-008**: Forestry AI's interpretation MUST stay the default when writing.
- **FR-009**: What a manifest holds, and which metrics are left out, MUST NOT change for any interpretation.
- **FR-010**: Choosing an interpretation MUST NOT change any reading option the user has set.

**Tables, samples and documentation**

- **FR-011**: The `Id` column MUST be removed from the four table definitions (`Stems`, `Logs`, `PartialLoads`,
  `ObjectEnds`).
- **FR-012**: The samples and their tests MUST use named members where they used `Id`.
- **FR-013**: Every README, change log and code comment that describes `Id` MUST say instead which members identify a
  metric. The change logs MUST list the removal as breaking.
- **FR-014**: The constitution MUST be amended to 4.0.0 with C1 as agreed.
- **FR-015**: `doc/Terms.md` MUST no longer list `Id` and `MetricIdentification` under "Not changed yet" once they are
  removed.

### Key Entities

- **Metric**: a written record: a stem, a log, a partial load or an object end.
- **Interpretation**: whose view decides which members identify a metric. Used only when writing.
- **Identification**: those members' values for one metric.
- **Fingerprint**: values that a duplicate always repeats, which reveal a reused key.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Every masked sample gives the same number of metrics as before, with the same value in every member except
  `Id`.
- **SC-002**: For every interpretation, the masked samples give the same number of stored metrics and duplicates as
  before.
- **SC-003**: The samples print the same figures as before.
- **SC-004**: No code, table definition, sample or README refers to a metric's `Id`, apart from change logs and the
  specs of earlier features.
- **SC-005**: Reading takes no longer per metric than before, within the performance tests' margin.

## Decisions (confirmed by the developer, 2026-12-29)

- **P1**: `Metric` stays although it becomes empty (FR-005). It still says which telemetries are written, and removing it
  would be another breaking change with no gain.
- **P2**: `Identification` goes entirely (FR-003). Forestry.ADX.StanForD joins keys with its `Delimiter`, and gets a
  delimiter of its own, so manifests stay the same.
- **P3**: Renaming comes later (`HarvestingIdentification` to `HarvestingInterpretation`, and everything named `Upload`
  or `Copies`). It belongs with the new resource options, so users meet the new names once.

## Out of Scope

- The new names in P3, resource options, and writing to ClickHouse or a local folder.
- An interpretation of the user's own, and what happens to a metric whose identification has bad or missing values.
- A papiNet interpretation for Forwarding.

## Assumptions

- Breaking changes are acceptable: the packages are only released as release candidates.
- Nothing stored needs to be migrated: the developer's Azure resources are gone (2026-12-29).
- The changes in Forestry.ADX.StanForD and the README of Forestry.ADX are part of this spec, as they were in spec 003,
  since they follow from the same removal.
