# Feature Specification: Upload Forwarding documents

**Feature Branch**: `adx-005-forwarding`

**Created**: 2026-12-21

**Status**: Implemented, 2026-12-21; before release: the fingerprint compared with papiNet's practice (T024) and the check on a
real cluster (T025)

**Input**: The developer (2026-12-21): Forestry.ADX.StanForD uploads Forwarding documents too, and can reference
Forestry.StanForD.Forwarding as a project before it is released. Same setup as Forestry AI's for Harvesting; the folder
is named for the partial load, partitioned as Harvesting is. papiNet's identification comes later.

## Driving needs

- **Forwarding is read but not uploaded.** Forestry.StanForD.Forwarding gives `PartialLoad` and `ObjectEnd`
  (StanForD spec 004); Forestry.ADX.StanForD only has presets for Harvesting.
- **Copies are the normal case.** A forwarder sends its earlier loads again in later documents. The masked samples hold
  5,755 partial loads, of which 371 are different.
- **The user should learn nothing new.** Someone who uploads Harvesting documents should do the same for Forwarding.

## What a partial load is identified by

The StanForD introduction says two things:

1. A load key is unique for its machine and never reset, unless the machine key changes. A partial load key is unique
   inside its load.
2. A partial load is one unloading: a unique combination of load, delivery and location. The location refers to its
   object, and the delivery to one or more products.

So the machine, load key and partial load key are enough to **identify** a partial load. The object, location and
delivery keys are **references** from it. Product keys are left out: a delivery can have several, so a partial load has
no single one.

The references still have a use. Forestry AI's identification uses the machine user id, which people set and which
stays the same when a machine's computer is wiped, while the load keys may start again. The **fingerprint** then tells a
new load from a copy (spec 003), and the references belong there.

Measured on the masked samples (371 partial loads, 106 of them repeated, 14,148 pairs of different loads in the same contract
and machine):

| Fingerprint | Copies that differ | Pairs of different loads that look the same |
|---|---|---|
| object, location, delivery | 0 | 4,032 |
| unloading time | 0 | 0 |
| **object, location, delivery, unloading time** | **0** | **0** |

The keys alone are not enough: most loads of a site share object, location and delivery. The load number is left out
because it may start again together with the keys.

**Which keys start again.** StanForD says neither load nor delivery keys are reset unless the machine key changes. In
the samples:

| Key | Starts again? |
|---|---|
| Load key | No, on none of the 6 machines (216 documents with loads). No load key and partial load key come back for another unloading, and load keys only grow with time |
| Load number | It is a running number that starts at 1 on 4 machines, whose load keys do not start at 1 |
| Delivery key | Yes, on 4 of 6 machines: every document starts again at 1 (StanForD spec 004, U9) |

So StanForD's own combination (machine, load, partial load) holds in every sample.

**Limits of the evidence**: six contracts, each with one machine, and no sample is known to come from a wiped computer.

## What an object end is

When the operator marks an object as finished, the machine writes an end date on it. The document then says "this object
is finished", and Forestry.StanForD.Forwarding turns that into one `ObjectEnd` (StanForD spec 004, R40). It is the only
sign in the document that forwarding is done, so it answers "which sites are ready for transport?".

- It is not a load and has no volume, so it gets a table of its own.
- Later documents may repeat it, so copies are left out as for loads.
- The samples hold 5, one for each of 5 objects. In 2 of them loads were unloaded 2 and 19 seconds **after** the end
  date, so "finished" does not mean that no load follows.
- An operator could end an object, continue, and end it again. No sample shows this. An example:

  | Document | Object | End date |
  |---|---|---|
  | Monday | 7 | Monday 15:00 |
  | Wednesday, after more loads | 7 | Wednesday 11:00 |

  Both rows are stored, and `UniqueObjectEnds()` answers Wednesday 11:00. Storing only the first would answer Monday for
  ever, with nothing to show it was wrong.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Upload a Forwarding document (Priority: P1)

A developer uploads a forwarder's document in one call. Its partial loads and object ends are placed in folders by date
and contract, as stems and logs are.

**Why this priority**: It is the feature.

**Independent Test**: Upload a masked document to Blob Storage in memory, and read the blobs' names and content.

**Acceptance Scenarios**:

1. **Given** a masked document, **When** it is uploaded with `UploadForwardingAsync`, **Then** its partial loads are in
   `partial-load/year=2026/month=02/day=24/contract=10000001/{machine}-{created}-{first load key}.jsonl.gz`, by the
   document's creation time in UTC.
2. **Given** a document whose object is finished, **When** it is uploaded, **Then** its object end is in `object-end/`,
   partitioned the same way.
3. **Given** a partial load without a contract, or with one that is not digits, **When** it is uploaded, **Then** the
   upload fails naming the load, with nothing stored.
4. **Given** a client that uploads both Harvesting and Forwarding documents, **When** both are uploaded, **Then** each
   uses its own preset.
5. **Given** a value the machine did not give, **When** the blob is read, **Then** the value is `null`, never 0.

---

### User Story 2 - A copy is not stored again (Priority: P1)

A forwarder sends a document that repeats earlier loads. Only the new ones are stored.

**Why this priority**: Without it, a partial load in the samples would be stored about 15 times on average.

**Independent Test**: Upload all masked Forwarding documents to Blob Storage in memory, in different orders.

**Acceptance Scenarios**:

1. **Given** the 217 masked documents, **When** they are uploaded in any order, **Then** 371 partial loads and 5 object
   ends are stored, each once.
2. **Given** a load whose key is known but whose fingerprint differs, **When** it is uploaded, **Then** it is stored and
   reported as a likely wipe (spec 003, FR-017).
3. **Given** an object end with another end date than the one stored, **When** it is uploaded with Forestry AI's
   identification, **Then** it is stored too.
4. **Given** a harvester and a forwarder with the same machine user id and contract, **When** both upload, **Then**
   neither takes the other's keys for copies.

---

### User Story 3 - Query the loads in ADX (Priority: P2)

A user runs a script that defines the external tables, and queries each load once.

**Why this priority**: The upload is only useful once it can be queried, but the blobs are of value before that.

**Independent Test**: The script's columns are compared with the metrics' members, as for `Harvesting.kql`. On a real
cluster, counts match.

**Acceptance Scenarios**:

1. **Given** `Forwarding.kql`, **When** it is compared with `PartialLoad` and `ObjectEnd`, **Then** every member has a
   column of the right type.
2. **Given** copies stored after a failure, **When** `UniquePartialLoads()` is queried, **Then** each partial load comes
   once.
3. **Given** an object with two end dates, **When** `UniqueObjectEnds()` is queried, **Then** it gives the one from the
   latest document.

---

### User Story 4 - Choose the identification (Priority: P3)

A user chooses StanForD's identification instead of Forestry AI's. One setting sets both the `Id` and what counts as a copy.

**Why this priority**: The default suits most users.

StanForD's identification uses only the keys its documentation names, even where practice differs. What is practical
belongs in Forestry AI's, and what the industry does in papiNet's (developer, 2026-12-21).

| Identification | Partial load's `Id` | Kept per | Key | Fingerprint |
|---|---|---|---|---|
| Forestry AI (default) | `MachineUserID`, contract, load key, partial load key | contract, `MachineUserID` | load key, partial load key | object, location and delivery keys, unloading time |
| StanForD | `MachineKey`, load key, partial load key | `MachineKey` | load key, partial load key | none |
| papiNet | later | | | |

An object end is kept in the same scope as its loads:

| Identification | Object end's `Id` | Key |
|---|---|---|
| Forestry AI (default) | `MachineUserID`, contract, object key | object key, end date |
| StanForD | `MachineKey`, object key | object key |

**A known limit of StanForD's**: two of the six machines give every object the key 1 (StanForD spec 004, R52). With this
identification such a machine's second object end is taken for a copy and not stored. The README says so.

**Acceptance Scenarios**:

1. **Given** each identification, **When** the masked documents are uploaded, **Then** 371 partial loads and 5 object
   ends are stored, with the `Id`s the table says.

### Edge Cases

- **Long load keys**: some machines write 18 digits, e.g. a date and time. They fit ADX's `long`, but tools that read
  JSON numbers as floating point round them. The blobs keep every digit; the check on a real cluster covers it.
- **Small blobs**: 208 of the 216 sample documents with loads bring something new, so nearly every document makes a
  blob, often of only a few loads. ADX reads many small files slowly. The same is true of Harvesting, and merging blobs
  is a feature of its own.
- **StanForD's manifest never closes**: it grows for as long as the machine lives (spec 003). Loads are far fewer than
  stems, so one manifest per machine is assumed to be enough.
- **A document without loads**: nothing is stored, and the upload succeeds.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Forestry.ADX.StanForD MUST offer `UploadForwardingAsync`, for a `Stream` and a `PipeReader`, and
  `AddForwarding` to adjust the preset, shaped as Harvesting's.
- **FR-002**: Partial loads MUST be placed in `partial-load/` and object ends in `object-end/`, partitioned by the
  document's creation date in UTC and by contract, as `stem/` and `log/` are.
- **FR-003**: Blob names MUST follow Harvesting's rule, with the first load key, or the object key for object ends.
- **FR-004**: The contract MUST be digits, as for Harvesting; anything else fails the upload.
- **FR-005**: `AddForwarding` MUST use Forestry AI's identification unless another is chosen.
- **FR-006**: The identifications MUST be those of User Story 4, and one setting MUST set both the `Id` and what the
  upload takes for a copy.
- **FR-007**: Forwarding's manifests MUST be apart from Harvesting's, and a partial load's key MUST never equal an
  object end's.
- **FR-008**: A number the machine did not give MUST be stored as `null`.
- **FR-009**: `Forwarding.kql` MUST define the external tables `PartialLoads` and `ObjectEnds`, and the functions
  `UniquePartialLoads()` and `UniqueObjectEnds()`.
- **FR-010**: The README MUST show the upload, the layout, the identification and its limits; its examples are tests.
- **FR-011**: Uploading Harvesting documents MUST work as before.

### Constitution

A1 says the bridge references Forestry.ADX and Forestry.StanForD.Harvesting "and nothing else". This feature needs
Forestry.StanForD.Forwarding added there, a MINOR amendment (1.3.0), proposed with the plan.

### Out of scope

- papiNet's identification for Forwarding, until the industry's practice has been read again.
- Quality documents, and merging small blobs.
- Calculating volume or distance per trip; Forwarding's README says how.

## Success Criteria *(mandatory)*

- **SC-001**: The 217 masked documents, in any order and with each identification, store 371 partial loads and 5 object
  ends.
- **SC-002**: Ten times as many loads need less than one more block of memory, beyond the manifest that lists their keys.
- **SC-003**: On a real cluster, `UniquePartialLoads() | count` gives 371 and `UniqueObjectEnds() | count` gives 5.
- **SC-004**: Every existing test of Forestry.ADX.StanForD passes unchanged, except the list of packages it may reference.

## Assumptions

- A forwarder keeps its machine user id after a wipe, as assumed for harvesters (spec 003).
- **Releasing**: the project reference is enough to build and test. Forestry.ADX.StanForD's next release has to wait
  until Forestry.StanForD.Forwarding has one, since a released package can only depend on released packages.

## Clarifications

### Session 2026-12-21

- Q: What does StanForD's identification use? → A: Only what the documentation says, machine, load and partial load
  keys, even where practice shows it to be wrong (developer).
- Q: Which folder names? → A: Singular as Harvesting's, in the form that is best practice (developer). Azure Storage and
  ADX prescribe none for folders. `partial-load` and `object-end` follow Azure's rule for container names (lower case
  and hyphens) and this package's own `manifest/forestry-ai/`.
- Q: Refuse StanForD's identification with an exception until Skogforsk has explained reset keys? → A: No. The samples
  show the delivery key reset, not the load key, and this identification does not use the delivery key (developer).
- Q: What happens when an object gets a new end date? → A: Both are stored, and queries use the latest document's
  (developer).

## Open

1. **The unloading time in Forestry AI's fingerprint**: proposed. The developer compares it with papiNet's practice before
   release; changing it later would take loads already stored for new ones. Building does not wait for it.
