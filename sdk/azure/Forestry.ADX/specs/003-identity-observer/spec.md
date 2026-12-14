# Feature Specification: Each stem stored once

**Feature Branch**: `adx-003-identity-observer`

**Created**: 2026-12-11

**Status**: Draft

**Input**: #191 (an Identity Observer and a manifest, so stems are stored once) and #190 (papiNet's identification as
its first interpretation). The developer (2026-12-11): the manifest lives in the same container, where the stem keys of
a machine and contract are tracked; Forestry AI's fingerprint is the stem number, the diameter and the butt log's
length, and the spec explains why.

## Driving needs

- **Copies are stored today** (spec 002): every Harvesting document repeats stems of earlier documents, and every copy
  is uploaded. `UniqueStems()` and `UniqueLogs()` remove them in each query, but storage, ingestion and every other
  reader still see them.
- **Stop copies before they are written** (#191): an upload decides for each stem whether it was uploaded before, and
  leaves out copies together with their logs. The writer (JSON Lines now, Parquet later) never sees a copy.
- **More than one way to say "the same stem"** (StanForD spec 003): StanForD's `Id`, papiNet's keys and Forestry AI's
  interpretation differ in what they group by. Forestry.ADX keeps the mechanism; Forestry.ADX.StanForD offers the
  interpretations.
- **Practice to follow** (StanForD spec 003, R38): the industry's reporting keeps an index per machine and object of
  the stem keys already handled, and passes on only stems new to it; the first copy wins.

## What exists today

Found while specifying (code read 2026-12-11):

- **One observer per upload** (spec 001): `TelemetryObserver` hears every telemetry, writes blocks per partition and
  telemetry type, and commits the blobs only after the deserialization has ended. A telemetry the blob definition gives
  no partition is not stored and is counted (`UploadResult.Ignored`, named `LeftOut` until 2026-12-13).
- **Logs come before their stem**: Forestry.StanForD.Harvesting completes a stem after its logs, so a stem's logs reach
  the observer first. A stem's `StemKey`, `StemNumber` and `DBH` come before its first log in the document, so the
  butt log can decide for its stem (research R2).
- **Blob names** (spec 001, R9): `{MachineUserID}-{created}-{first StemKey}.jsonl.gz`, characters outside
  `a-z A-Z 0-9 = / - .` mapped (letters lose their marks, others become `-`). A resent document is reported as
  `AlreadyUploaded`; stems repeated in a later document are stored again.
- **Every interpretation's members on stems and logs** (StanForD spec 003): `MachineKey`, `MachineUserID`,
  `ObjectKey`, `StemKey`, `LogKey`, `StemNumber`, `DBH`, the contract and the log lengths.
- **R18** (spec 001 research): a manifest with a lease, out of scope then. Its flow is the starting point here.

## The fingerprint: why stem number, diameter and butt log length

An interpretation identifies a stem by a **scope** (which manifest it belongs to) and a **key** within it. A key already
in the manifest normally means a copy. It can also mean a different stem: a harvester whose computer was wiped can start
its stem keys again. The **fingerprint** tells the two apart. It never identifies a stem; it only guards against
dropping a real stem as a copy.

A fingerprint can be wrong in two ways:

| It fails when… | Result | How often |
|---|---|---|
| copies of one stem differ | a copy is stored as a new stem: the duplicates this feature exists to prevent | every resend, daily |
| different stems with the same key match | a real stem is dropped | only after a wipe |

So a value goes in the fingerprint only if it **never** differs between copies, and among those, the ones that best tell
different stems apart are chosen. Measured on the masked samples (35,605 different stems, 6,108 of them repeated; the
wipe simulated as in spec 002, by giving half of each machine's stems the other half's keys and stem numbers, 17,801
pairs):

| Fingerprint (with the key) | Copies that differ | Different stems taken as copies |
|---|---|---|
| stem number, diameter (DBH) | 0 | 0.64% (114) |
| stem number, DBH, species group | 0 | 0.25% (45) |
| **stem number, DBH, butt log length** | **0** | **0.01% (2)** |
| stem number, DBH, species group, butt log length | 0 | 0.01% (1) |
| stem number, DBH, every log length | 0 | 0% |

- **Species group** has few values in one object (a harvester fells mostly two or three species there), so it only
  halves the loss. Once the butt log's length is in, it adds almost nothing.
- **The butt log's length** is the operator's or the bucking computer's choice, in centimetres, so it varies far more
  between stems. It is written once and never changes between copies.
- **Every log length** would lose nothing in the samples, but makes the fingerprint as long as the stem's logs; the butt
  log alone comes close enough.
- **Position was considered and rejected.** The crane tip is where the tree stood and tells trees apart best, but copies
  of a stem are written with different precision (5 against 9-10 decimals in the samples), so equality fails and a
  tolerance would be needed, whose right size is unknown; about 1% of stems have no crane tip. A fingerprint that fails
  on copies defeats its purpose.

**Limits of the evidence**: nearly all repeated stems come from one machine; the wipe is simulated, and no sample is known
to come from a wiped computer.

Not every interpretation needs a fingerprint: the practice papiNet stands for (R38) uses none, and the first copy seen
wins.

## Clarifications

### Session 2026-12-11

- Q: Where does the manifest live? → A: In the same container as the blobs, outside `stem/` and `log/`, under
  `manifest/`, so ADX's external tables never read it and deleting the container removes both (developer).
- Q: Which values make Forestry AI's fingerprint? → A: Stem number, DBH and the butt log's length; species group is
  left out (developer, measured above).
- Q: Does the ADX query follow the observer's fingerprint? → A: Yes. Stems gain a `ButtLogLength` member
  (Forestry.StanForD.Harvesting), uploaded as a column, and `UniqueStems()` groups by it in place of species group, so
  the query and the observer agree (developer).
- Q: Is the identification opt-in? → A: No. Forestry.ADX.StanForD's `AddHarvesting()` adds Forestry AI's identification
  automatically: the machine user id, the contract number and the stem key, with the fingerprint where a key comes again
  (developer). papiNet's and StanForD's are offered instead of it.
- Q: How long does an upload wait for a manifest another upload holds? → A: 30 seconds by default, configurable; leases
  of 15 seconds, renewed while the upload runs. A manifest is held for one file's upload, normally a second or two (a
  machine's file arrives, an event starts the upload); 30 seconds outlasts a crashed holder's lease, which is never
  released, and a burst of a few files from one machine (developer, 2026-12-11).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - A copy is not stored again (Priority: P1)

A harvester sends a document repeating stems already uploaded. Only the stems new to the manifest are stored, each with
its logs; the copies and their logs are left out and counted.

**Why this priority**: It is the feature: what is stored is what was felled, once.

**Independent Test**: Upload two masked documents of one machine to Blob Storage in memory, the second repeating stems of
the first; the second's blobs hold only its new stems and their logs.

**Acceptance Scenarios**:

1. **Given** the 20 documents of masked contract 03687424 uploaded oldest first, **When** the blobs are read, **Then**
   they hold 6,024 stems and 16,659 logs, each once.
2. **Given** the same documents uploaded newest first, or in any other order, **When** the blobs are read, **Then** they
   hold the same 6,024 stems and 16,659 logs.
3. **Given** a document whose stems are all copies, **When** it is uploaded, **Then** no blob is committed for it and the
   result counts every stem and log as a copy.
4. **Given** a document uploaded again, **When** it is uploaded, **Then** nothing is stored and the manifest is
   unchanged.

---

### User Story 2 - A reused key keeps its stem (Priority: P1)

A harvester's computer is wiped and its stem keys start again. A stem whose key is in the manifest, but whose
fingerprint differs, is stored as a new stem.

**Why this priority**: Losing felled timber is worse than any duplicate, because nothing shows it (spec 002).

**Independent Test**: Upload a masked document, then a copy with its stem keys given to other stems; the second's stems
are stored.

**Acceptance Scenarios**:

1. **Given** a key in the manifest with another fingerprint, **When** the stem is uploaded, **Then** it is stored with
   its logs, and the manifest holds both fingerprints for that key.
2. **Given** the simulated wipe of the masked samples, **When** both halves are uploaded, **Then** at least 99.9% of the
   stems whose keys were reused are stored.
3. **Given** an interpretation without a fingerprint, **When** a key in the manifest comes again, **Then** it is a copy,
   whatever its values.
4. **Given** a key in the manifest with another fingerprint, **When** the stem is uploaded, **Then** a `FingerprintMismatch`
   diagnostic event names the manifest, the key and both fingerprints; with `FingerprintMismatch = Ignore` the stem and its
   logs are not stored and are counted as ignored, and with `FingerprintMismatch = Fail` the upload fails naming the key, nothing committed.

---

### User Story 3 - Uploads of one machine at the same time (Priority: P2)

Two uploads holding stems of the same scope run at once, from one process or two. Each stem is stored once, and none is
lost.

**Why this priority**: Clients upload in parallel (a folder, a queue); without it the manifest loses one upload's
entries.

**Independent Test**: Two uploads against Blob Storage in memory, the second starting while the first holds the lease.

**Acceptance Scenarios**:

1. **Given** an upload holding a scope's manifest, **When** a second upload reaches a stem of that scope, **Then** it
   waits until the manifest is released, then reads it as the first left it.
2. **Given** an upload waiting longer than its maximum wait, **When** the wait ends, **Then** the upload fails with
   nothing committed, saying which manifest it waited for.
3. **Given** an upload holding a manifest longer than a lease lasts, **When** it continues, **Then** the lease is
   renewed until the manifest is saved or released.

---

### User Story 4 - A failure loses no stem (Priority: P2)

An upload fails or is cancelled: before its commits, between its commits and saving the manifest, or while saving it.

**Why this priority**: Saving in the wrong order loses stems silently; the right order only risks duplicates, which
`UniqueStems()` still removes.

**Independent Test**: Fail Blob Storage in memory at each step.

**Acceptance Scenarios**:

1. **Given** a failure before the commits, **When** the upload ends, **Then** nothing is committed, the manifest is
   unchanged and released.
2. **Given** a failure after the commits and before the manifest is saved, **When** the document is uploaded again,
   **Then** its stems are stored again (duplicates), never lost.
3. **Given** a manifest released without saving, **When** the next upload reads it, **Then** it reads the last saved
   version.

---

### User Story 5 - Choose the interpretation (Priority: P2)

A user of Forestry.ADX.StanForD chooses how stems are identified: Forestry AI's interpretation, papiNet's (#190) or
StanForD's. One setting chooses both the metrics' `Id` and how the upload decides copies (research R15).

**Why this priority**: The interpretations answer to different readers; papiNet's matches the industry's practice.

**Independent Test**: Upload the same masked documents with each interpretation; each manifest is named and filled as
the table below says.

| Interpretation | Stem `Id` | Scope (one manifest each) | Key | Fingerprint |
|---|---|---|---|---|
| Forestry AI | `MachineUserID`, contract, `StemKey` | contract, `MachineUserID` | `StemKey` | stem number, DBH, butt log length |
| papiNet | `MachineKey`, `ObjectKey`, `StemKey` | `MachineKey`, `ObjectKey` | `StemKey` | none |
| StanForD | `MachineKey`, `StemKey` | `MachineKey`, block of `StemKey / 100000` | `StemKey` | none |

**Acceptance Scenarios**:

1. **Given** each interpretation, **When** the 20 documents of 03687424 are uploaded, **Then** 6,024 stems and 16,659
   logs are stored.
2. **Given** papiNet's interpretation, **When** a stem key comes again in another object of the same machine, **Then**
   it is a new stem.
3. **Given** a `MachineKey` that is not a GUID, **When** it is in a scope, **Then** it is compared as written.
4. **Given** an interpretation chosen once, **When** a document is uploaded, **Then** its stems' and logs' `Id`s are
   built as the table says, and copies are decided by the same interpretation.

---

### User Story 6 - The result and the README say what happened (Priority: P3)

The upload result counts the copies left out, by telemetry type, beside the blobs and `Ignored`. The README of each
package says how stems are identified, where the manifest lives and what it costs, and the limits.

**Why this priority**: A user who sees fewer stems than the document holds must be able to tell why.

**Acceptance Scenarios**:

1. **Given** an upload with copies, **When** it completes, **Then** the result counts them by telemetry type.
2. **Given** the READMEs, **When** read, **Then** every C# example in them is a test.

### Edge Cases

- **A log whose stem never comes** (a document cut mid-stem): its butt log decided and its logs went on; the key is
  not recorded, and the open key is handled as an invalid identity (FR-010). A later complete copy stores the stem.
- **A stem without logs**: Forestry AI's fingerprint uses the stem number and DBH alone.
- **A document with two contracts or objects** (2 of 254 samples): two scopes, two manifests, both held until the end.
- **Two uploads taking two scopes in opposite orders**: one waits for the other until its maximum wait, then fails; no
  deadlock lasts.
- **A machine user id with characters blob names do not allow** (e.g. `Skördare 7/B`): escaped in the manifest's name
  (`Sk=C3=B6rdare=207=2FB`), so it never shares a manifest with `Skordare-7-B`.
- **A scope that never closes**: StanForD's scope is a machine's whole life, so its manifest grows with every stem the
  machine fells (millions over its life). Reading it whole would break bounded memory (FR-013); the plan splits a
  manifest so an upload reads only the part its keys fall in. Forestry AI's scope closes with the contract, papiNet's
  with the object.
- **A wipe under an interpretation without a fingerprint** (StanForD, papiNet): a reused key is a copy, so stems
  felled after the wipe whose keys were used before are dropped, and nothing says so. Only Forestry AI's fingerprint
  can show a likely wipe (FR-017, research R14). Whether a wipe also changes `MachineKey` is not known.
- **A manifest written by a newer schema version**: the upload fails, naming the version, rather than lose entries.
- **Blobs uploaded before this feature**: their stems are not in any manifest, so a later upload stores them again, and
  they have no `ButtLogLength`, so `UniqueStems()` counts such a stem once among the old blobs and once among the new.
  Upload into an empty container, or upload the old documents again.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Forestry.ADX MUST let an upload be configured with an identification that gives each telemetry a scope, a
  key and an optional fingerprint, and says whether the telemetry is the identified one (a stem) or follows it (a log).
- **FR-002**: The identity step MUST run before a telemetry is written, so the writer never sees a copy.
- **FR-003**: A telemetry whose key is in its scope's manifest with the same fingerprint, or with none, MUST be left out
  as a copy, together with the telemetries that follow it; any other MUST be stored and added to the manifest.
- **FR-004**: The manifest MUST be one blob per scope in the upload's container, under `manifest/{identification}/`,
  named from the scope with every character outside `a-z A-Z 0-9 .` escaped, so each scope has a name of its own
  (plan, R5), and holding the scope as written.
- **FR-005**: The manifest MUST have a fixed JSON schema with a version, and hold per scope its keys and each key's
  fingerprints.
- **FR-006**: An upload MUST take a lease on a scope's manifest before deciding about its first telemetry, renew it
  while uploading, and release it at the end.
- **FR-007**: An upload MUST wait for a manifest leased by another, up to a maximum wait set in the options (30 seconds by
  default), and then fail with nothing committed. Leases MUST last 15 seconds and be renewed while the upload runs.
- **FR-008**: The manifest MUST be saved only after every blob of the upload is committed; on any failure before that,
  it MUST be released unsaved.
- **FR-009**: Keys and scopes MUST be compared as written (text), never parsed.
- **FR-010**: A telemetry the identification cannot place (no key, or a key whose stem never completed) MUST be handled by a
  reaction set in the options: stored, ignored (not stored, counted in `Ignored`), or the upload failed.
- **FR-011**: The upload result MUST count the copies left out, by telemetry type, apart from `Ignored`: telemetries not
  stored by choice (no partition, or an `Ignore` reaction).
- **FR-012**: Forestry.ADX.StanForD MUST offer the three interpretations of User Story 5 for Harvesting uploads, each
  chosen by one setting that configures both the metrics' `Id` and the upload's identification.
- **FR-013**: Memory MUST stay bounded: the manifests of the scopes in use, and one decision per key until its stem
  completes; no telemetry is held (constitution C3). The first telemetry of a key (a stem's butt log, or a stem without
  logs) decides, and the key is recorded when its stem completes.
- **FR-014**: The READMEs MUST explain the identification, the manifest and its place, the fingerprint and why, and the
  limits.
- **FR-015**: Forestry.StanForD.Harvesting's `Stem` MUST carry `ButtLogLength`, its first log's length, empty for a stem
  without logs; Forestry.ADX.StanForD MUST declare it in `Harvesting.kql`, and `UniqueStems()` MUST group by contract,
  `MachineUserID`, `StemKey`, `StemNumber`, `DBH` and `ButtLogLength`. Its `Log` MUST carry its stem's `DBH`, so the
  butt log carries the whole fingerprint.
- **FR-016**: `AddHarvesting()` MUST add Forestry AI's identification unless another is chosen.
- **FR-018**: Forestry.StanForD.Harvesting MUST let the building of `Stem.Id` and `Log.Id` be configured
  (`HarvestingOptions.MetricIdentification`), StanForD's `{MachineKey}_{StemKey}` by default; the other interpretations'
  `Id`s MUST be in Forestry.ADX.StanForD.
- **FR-017**: A stem whose key is in its manifest with other fingerprints (a likely wipe) MUST be reported as a
  diagnostic event, and handled by a reaction set in the options: stored (the default), ignored, or the upload failed.

### Out of scope

- Indexing logs: they follow their stem, as in practice (R38).
- Whole-document checks by file name or by the other StanForD schema (R38 steps 1 and 2): uploads take streams, and
  file names are the caller's (spec 001).
- Removing copies already stored; `UniqueStems()` and `UniqueLogs()` stay for them.
- Forwarding and Quality documents.

### Key Entities

The terms, as spec 003 and the code use them (developer, 2026-12-13: "a growing number of terms makes it easy to get
confused"). The same list is in `TelemetryIdentification`'s documentation.

| Term | Means | Example (Forestry AI's identification) |
|---|---|---|
| **Identification** | the rule for every telemetry of an upload: `TelemetryIdentification`, chosen by name | `forestry-ai` |
| **Identity** | what the rule gives one telemetry, `TelemetryIdentity`: scope, key, fingerprint, identified or follower | stem 619254 of contract 10000001 |
| **Scope** | which manifest holds the key | contract `10000001`, machine user id `EX-H01` |
| **Key** | what is unique within the scope; a listed key was stored before | stem key `619254` |
| **Fingerprint** | values that never differ between copies of a stem | `StemNumber:DBH:ButtLogLength` |
| **Identified telemetry** | the telemetry the key belongs to; when it completes, its key is recorded | the stem |
| **Follower** | a telemetry of the same key, following the decision of the first one to come | its logs |
| **Manifest** | one blob per scope listing its keys and fingerprints; leased while an upload decides, saved after its commits | `manifest/forestry-ai/10000001-EX=2DH01.json` |
| **Copy** | a telemetry whose key (and fingerprint) are listed: not stored, counted in `UploadResult.Copies` | the stem uploaded again |
| **Fingerprint mismatch** | a listed key with another fingerprint, a likely wipe; reacts by `UploadOptions.FingerprintMismatch` | stem key 619254 reused after a wipe |
| **Invalid identity** | a telemetry without an identity (a missing key value, or a type the identification has no rule for), or followers whose identified telemetry never came; reacts by `UploadOptions.InvalidIdentity` | logs without their stem |
| **Reaction** | `IdentityReaction`: `Fail` (nothing committed), `Ignore` (left out, counted in `UploadResult.Ignored`), `Set` (stored) | |
| **Ignored** | telemetries not stored by choice: no partition from the blob definition, or an `Ignore` reaction | |

**Not to be confused**: a telemetry's **`Id` column** (Forestry.StanForD.Harvesting's `MetricIdentification`) names a
stem for queries in ADX; the **identification** here decides what an upload stores. Forestry.ADX.StanForD's
`UseIdentification` sets both from one name (R15), so they agree.

## Success Criteria *(mandatory)*

- **SC-001**: With each interpretation, the 20 documents of masked contract 03687424, in any order, store 6,024 stems and
  16,659 logs.
- **SC-002**: In the simulated wipe, at least 99.9% of the stems whose keys were reused are stored with Forestry AI's
  interpretation.
- **SC-003**: No failure, at any step of a test upload, loses a stem that was not stored before.
- **SC-004**: Two uploads at once of the same scope store each stem once.
- **SC-005**: On a real cluster, `external_table("Stems") | count` equals `UniqueStems() | count` after uploading the
  20 documents of 03687424 into an empty container.
- **SC-006**: Forestry.ADX's performance test stays within its margin with an identification configured.

## Assumptions

- A machine keeps its machine user id after a wipe, since people set it (spec 002).
- Blob leases (15-60 seconds, renewable) and conditional writes behave in the fake as in Blob Storage; the real check
  (SC-005) confirms them.
- A manifest costs about 25 bytes a stem. **How many stems one contract and one machine user reach has no
  statistics**: the eight masked contracts hold 108 to 12,619 unique stems, the largest about 315 KB, and 12,619 is
  taken as a large contract (research R4). `MaxManifestSize` (16 MiB, about 670,000 stems) fails an upload rather
  than break bounded memory; numbers from real uploads should confirm the default.
- One contract is harvested by one machine (**to be confirmed with the industry**); `MachineUserID` stays in Forestry
  AI's scope for the exception, and nothing in this spec depends on the assumption
  (research R12).
