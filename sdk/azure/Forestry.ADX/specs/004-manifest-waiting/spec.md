# Feature Specification: Uploads of one scope wait in order

**Feature Branch**: `adx-004-manifest-waiting`

**Created**: 2026-12-14

**Status**: Implemented (2026-12-15); real-cluster run in quickstart.md

**Input**: #219. ADX spec 003's real-cluster check (T057, 2026-12-14): two processes uploaded one contract's 20
documents at once; one finished, the other failed after `MaxManifestWait` (30 s) with a `TimeoutException`, nothing
committed. The developer (2026-12-14): the expected pipeline is event-driven (a document's blob is created, a message is
handled, the handler runs the client); how far apart a machine's documents come decides how often uploads wait, and
**how often machines send documents is not information in circulation in the forestry industry**, so it is to be
relayed in the samples and the StanForD message READMEs, from a repeatable measurement.

## Driving needs

- **A waiting upload is starved** (#219): an upload holding a manifest releases it after its document and, uploading
  the next document of the same scope, leases it again within milliseconds. A waiting upload retries after 250 ms,
  doubling to 2 s (spec 003, R6), and rarely finds the manifest free. Blob leases have no queue.
- **Fairness is cheap inside one process**: uploads in one client that wait for the same manifest can line up in
  order without touching Blob Storage. An Azure Functions host handling a burst of documents in parallel is one
  process.
- **Between processes the SDK cannot queue**: Blob Storage gives no queue and the SDK builds no distributed lock. The
  pipeline serializes a scope (one consumer per scope); the SDK spreads its retries and says so.
- **Machine transfer times are unknown in the industry**: how often a harvester or forwarder sends a document, how
  far apart, at which hours. The masked samples hold 515 documents (Harvesting, Forwarding and Harvesting quality) with their creation times kept; measured once
  (2026-12-14), they give the first answer.
- **An upload took 12-15 s** against Blob Storage in North Europe (T057). Most of it was a new token per request
  (about 1 s each from the Azure CLI credential); Forestry.Core rc.2 reuses tokens (#222) and the rerun was several
  times faster, but not timed. Where the remaining time goes is not measured.

## What exists today

Found while specifying (code and samples read 2026-12-14):

- **Leases** (spec 003, `ManifestLeases`): 15 s, renewed every 10 s; acquiring retries after 250 ms, doubling to 2 s,
  until `MaxManifestWait`, then throws `TimeoutException` naming the manifest ("Nothing of the document was
  committed."). Commit, then save, then release (R7).
- **A manifest's scope** is the identification's: with `forestry-ai`, the contract **and** the machine user id
  (`manifest/forestry-ai/{contract}-{machine user id}.json`). Different machines never share a manifest.
- **The manifest is read whole and saved whole** for each document: about 150 KB for the T057 contract (6,024 keys).
- **The upload sample** uploads a contract's documents one after another, in file name order, from one process. Its
  file names begin with the creation time (`2026-01-27-1605-2.fpr.gz`), so name order is nearly creation order.
- **The masked samples** keep creation dates as written (local time with its offset, e.g. `+01:00`), and mask
  contracts and machine user ids consistently, so documents of one machine and contract line up.
- **Measured on the samples (2026-12-14, a one-off script)**:

  | | Harvesting | Forwarding | Harvesting quality |
  |---|---|---|---|
  | Documents | 246 | 217 | 52 |
  | Scopes (contract × machine) | 8 | 6 | 5 |
  | Contracts with more than one machine | none | none | none |
  | Time between documents of a scope, median | 60 min | 49 min | 2 h |
  | 25th / 75th / 90th percentile | 60 min / 3 h / 16 h | 9 min / 1.7 h / 8 h | 1 min / 25 h / 72 h |
  | Gaps under 1 minute | 3 of 238 | 52 of 211 | 13 of 47 |
  | Per scope, median gap | 60-368 min, in multiples of 60 | 0-2,749 min | 1-1,591 min |

  A scope is the document's `ContractNumber` and `MachineUserID`, as the upload client's. Every masked document has
  both (checked 2026-12-15; an earlier count of documents without them matched only elements without attributes); 6 of
  515 name another contract than the folder they are filed in, and count under the contract they name.

  Production peaks around midday, rising from 08 and slowing from 16, but goes on at all hours; 8 contracts are a
  narrow picture, so the tables give only morning, afternoon and off-hours. Harvesters appear to send on an
  interval set on the machine (60, 120, 240 minutes); forwarders send in bursts (seven documents within two minutes).
  Why, the documents do not say.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Uploads in one process wait in order (Priority: P1)

A handler uploads several documents of one machine and contract at the same time, in one process. Each upload waits
for the one before it, in the order they asked for the manifest, and none times out while the others make progress.

**Why this priority**: It is the case the SDK can solve completely, and the one a host processing a burst meets.

**Independent Test**: In memory, start several uploads of one scope at once in one client; each completes, in the
order they asked, with the right counts, and none polls the lease while another upload of the same client holds it.

**Acceptance Scenarios**:

1. **Given** one client and three uploads of one scope started together, **When** they run, **Then** they hold the
   manifest one at a time in the order they asked, and all three succeed.
2. **Given** an upload waiting in the client's queue behind uploads that together take longer than `MaxManifestWait`,
   **When** its turn comes, **Then** it proceeds and succeeds: the queue has no deadline, only the lease does.
3. **Given** an upload waiting in the queue, **When** its cancellation token is cancelled, **Then** it leaves the queue
   at once, nothing committed, and the next upload is not delayed.
4. **Given** uploads of two scopes in one client, **When** they run together, **Then** neither waits for the other.

---

### User Story 2 - Uploads in several processes are spread (Priority: P2)

Two processes upload documents of one scope. The waiting one retries at moments spread at random, so it is not
always behind; the READMEs say this case is not supported and how a pipeline avoids it.

**Why this priority**: The SDK can only improve the odds here; the pipeline decides.

**Independent Test**: In memory, with a controlled clock and random source, a waiting upload's retries fall within
their bounds and are not all equal; the README section on uploads at the same time is a test.

**Acceptance Scenarios**:

1. **Given** a manifest leased by another client, **When** an upload waits, **Then** each retry comes after a delay
   that is random within its bounds, never longer than the longest retry, and the total stays within
   `MaxManifestWait`.
2. **Given** Forestry.ADX's README, **When** a developer reads "Uploads at the same time", **Then** it says uploads of
   one scope from several processes at once are not supported, and that an event-driven pipeline hands each scope to
   one consumer at a time (for example a queue's sessions keyed by the scope), shows a bounded parallel loop over
   many documents in one client, and links to the setup guide for loading many documents (FR-014).

---

### User Story 3 - How often machines send documents (Priority: P1)

A reader of the samples or of a StanForD message package learns how often harvesters and forwarders send documents:
how far apart, in the morning, the afternoon or off-hours, in bursts or on an interval. The numbers come from a measurement anyone can
run again on the masked samples.

**Why this priority**: The developer's priority: the industry does not have this information, and it decides how an
ingestion pipeline is built (and how often uploads wait).

**Independent Test**: Run the measurement on the masked samples; it prints the tables the READMEs show, and a test
fails when a README's table and the measurement disagree.

**Acceptance Scenarios**:

1. **Given** the masked samples, **When** the measurement runs, **Then** it prints per message (Harvesting,
   Forwarding, Harvesting quality): documents, scopes, contracts with more than one machine, the time between documents of a scope
   (median, percentiles, gaps under 1 and 5 minutes), each scope's median, and the share of documents sent in the morning, the afternoon and off-hours.
2. **Given** the samples README and Forestry.StanForD.Harvesting's README, **When** a reader looks for how often
   machines send, **Then** each shows the measured table, its date, what was measured and its limits, and how to run it
   again.
3. **Given** a document added to the samples, **When** the tests run, **Then** a README whose table no longer matches
   the measurement fails, naming the table.

---

### User Story 4 - The upload sample and the real-cluster check (Priority: P2)

The upload sample uploads a contract's documents in creation-time order. The real-cluster check's step 5 shows the
cases that are supported: two contracts at the same time (no waiting), and several documents of one scope in one
process (in order, no timeout).

**Why this priority**: The T057 step that failed tested an unsupported case; the check should show the supported ones.

**Independent Test**: The sample's tests show the documents uploaded in creation-time order; quickstart's step 5
describes the two cases and their expected results.

**Acceptance Scenarios**:

1. **Given** documents whose file names and creation times disagree in order, **When** the sample uploads them,
   **Then** it uploads them in creation-time order.
2. **Given** the real cluster, **When** two contracts are uploaded at the same time, **Then** both succeed and neither
   reports waiting; **When** one scope's documents are uploaded in parallel in one process, **Then** all succeed.

---

### User Story 5 - Where an upload's time goes (Priority: P3)

A developer sees how long an upload spent waiting for its turn, in contention with other processes, loading the
identification, serializing, uploading and committing metrics, and saving and releasing the identification.

**Why this priority**: Needed to decide whether saving the whole manifest per document is worth changing; not needed
for fairness.

**Independent Test**: An upload's result, or the diagnostics, give the time per phase; a test checks the phases add up
within the upload's total.

**Acceptance Scenarios**:

1. **Given** an upload with an identification, **When** it completes, **Then** `UploadResult.Timings` gives each phase
   (`DocumentWait` to `IdentificationRelease`) and `Total`, and the phases add up to `Total`.
2. **Given** the real cluster, **When** the T057 contract is uploaded, **Then** the times per phase are recorded in
   quickstart.md.

---

### Edge Cases

- An upload waiting in the client's queue whose turn comes after `MaxManifestWait`: it proceeds; the queue cannot get
  stuck (every holder releases, done or failed), so only the caller's cancellation token ends that wait.
  `MaxManifestWait` starts at its turn and counts only the wait for the lease.
- An upload ahead in the queue fails or is cancelled: the next one gets its turn at once.
- A manifest held by another process while uploads of this client wait for it: only the first in the client's queue
  polls the lease; the others wait in the queue.
- Two clients in one process: each has its own queue; they meet at the lease as two processes do.
- A scope with no identification (no manifest): nothing waits, as today.
- A sample document with no creation date, or with a creation date earlier than the previous document's: the
  measurement counts it and says so, rather than giving a negative gap.
- Two documents with the same creation time (sent twice): a gap of 0, counted under 1 minute.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Uploads of one client waiting for the same manifest MUST hold it one at a time in the order they asked
  for it.
- **FR-002**: An upload's wait in the client's queue MUST have no deadline other than its cancellation token. From
  its turn, its wait for the lease MUST count against `MaxManifestWait` and fail as today (`TimeoutException`, the
  manifest named, nothing committed) when it passes, the message saying another process held the manifest.
- **FR-003**: An upload whose cancellation token is cancelled while it waits MUST stop waiting at once, nothing
  committed, without delaying the uploads behind it.
- **FR-004**: The client's waiting MUST NOT hold memory for scopes no upload is waiting for.
- **FR-005**: A waiting upload's retries of the lease MUST be spread at random between bounds, never longer than the
  longest retry; the random source and the clock MUST be replaceable in tests.
- **FR-006**: The order of saving MUST stay: commit, then save, then release (spec 003, R7).
- **FR-007**: Forestry.ADX's README MUST say that uploads of one scope from several processes at once are not
  supported, and how an event-driven pipeline serializes a scope.
- **FR-008**: The samples MUST hold a measurement of how often machines send documents, run on the masked samples,
  per message (Harvesting, Forwarding, Harvesting quality): documents, scopes, contracts with more than one machine, the time between a
  scope's documents (median, 25th, 75th, 90th percentile, under 1 and under 5 minutes), each scope's median, and
  the share of documents sent in the morning (06-12), the afternoon (12-18) and off-hours (18-06).
- **FR-009**: The samples README and Forestry.StanForD.Harvesting's README MUST show the measured Harvesting table,
  with its date, its limits and how to run it again; the Forwarding and Harvesting quality tables MUST be in the
  samples README, and in Forestry.StanForD's README until each message has a package of its own.
- **FR-010**: A test MUST fail when a README's transfer-time table disagrees with the measurement.
- **FR-011**: The upload sample MUST upload a contract's documents in creation-time order.
- **FR-012**: An upload MUST make the time it spent per phase available: waiting for its turn, contention with other
  processes, loading the identification, serializing, uploading and committing metrics, saving and releasing the
  identification.
- **FR-013**: quickstart.md's step 5 MUST describe two contracts at once and one scope in parallel in one process, with
  their expected results.
- **FR-014**: Forestry.ADX's README MUST show, briefly, how to upload many documents from one client (a bounded
  parallel loop, one upload per document) and link to a setup guide in the samples that covers loading many documents
  to try analysis out: creating and deleting the resources, scopes and order, parallel uploads, several processes by
  contract, and reading the timings.

### Out of scope

- A distributed lock or queue in Blob Storage.
- Reading manifests forward-only (#216).
- Saving only what changed in a manifest, unless User Story 5's measurement shows the save is most of an upload's time.
- Why machines send when they do (settings on the machine, the operator): the measurement reports, it does not
  explain.
- Messages other than Harvesting, Forwarding and Harvesting quality (none in the samples).

### Key Entities

- **Manifest queue**: the uploads of one client waiting for one manifest name, in order; exists only while an upload
  waits.
- **Transfer times**: per message, the measured gaps between a scope's documents and their share in the morning, the afternoon and off-hours,
  with the date and the documents measured.
- **Upload timings**: the time an upload spent per phase.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Twenty uploads of one scope started together in one process all succeed, in order, with the default
  `MaxManifestWait`, however long each takes (in memory, with the fake clock).
- **SC-002**: The T057 contract's 20 documents uploaded in parallel in one process on the real cluster: all succeed,
  6,024 stems and 16,659 logs.
- **SC-003**: Two contracts uploaded at the same time on the real cluster: both succeed, neither waits.
- **SC-004**: The transfer-time tables in the READMEs equal the measurement's output; the measurement runs on the
  masked samples in under a minute.
- **SC-005**: The time per phase of an upload adds up to within 5% of its total.
- **SC-006**: Memory stays bounded: no growth with the number of scopes an idle client has seen.

## Assumptions

- Masking keeps creation dates as written and masks contracts and machine user ids consistently, so the samples'
  gaps are the real gaps of those machines.
- The samples are 8 contracts of one region and season (January to March 2026); the measurement says so and its
  numbers are not the industry's average.
- One contract is harvested by one machine in all samples; nothing in this spec depends on it, since scopes include
  the machine user id.
- Uploads of one scope in several processes stay rare in an event-driven pipeline: a scope's documents come a median
  of an hour apart and an upload takes seconds.
