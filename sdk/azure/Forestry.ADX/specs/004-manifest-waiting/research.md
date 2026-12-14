# Research: Uploads of one scope wait in order

Decisions for ADX spec 004 (#219). Each is a proposal until the developer agrees (C6).

## R1. A queue per manifest name, in the client

**Decision**: `AzureDataExplorerClient` owns an internal `ManifestQueue`: for each manifest name an upload is waiting
for or holding, a first-in first-out line of waiters. `ManifestLeases.AcquireAsync` first takes its turn in the line,
then leases the manifest as today; `ReleaseAsync` releases the lease, then passes the turn to the next waiter. A name's
line is removed when no upload holds or waits for it (FR-004).

The layer underneath, for three uploads A, B, C of one scope in one client:

```text
time ->        0 ms              4 s (A done)          8 s (B done)
queue          [A] [B] [C]       [B] [C]               [C]
lease          A leases          A releases;           B releases;
                                 B leases at once      C leases at once
Blob Storage   1 lease call      1 release + 1 lease   1 release + 1 lease
```

Without the queue, B and C both poll the lease every 250 ms to 2 s, and A, uploading its next document, usually wins
again.

**Rationale**: inside one process fairness costs nothing: only the head of the line touches Blob Storage, so the other
waiters make no calls. A turn is handed over in the order asked (FR-001), which `SemaphoreSlim` does not promise; the
line is a list of `TaskCompletionSource` under a lock, as `System.Threading.Channels` does internally.

**Alternatives considered**: `SemaphoreSlim` per name (no FIFO guarantee; removing idle ones needs a count anyway);
holding the lease across documents (a lease outliving its upload breaks R7's "released at the end"); one queue per
`ManifestLeases` (per upload: does not line up different uploads).

**Limit**: an upload holding two scopes' manifests, waiting for a third another upload of the client holds, can wait
until `MaxManifestWait`, as it can across processes today. Harvesting documents hold one scope.

## R2. `MaxManifestWait` counts the line and the lease together

**Decision**: the deadline is set when an upload asks for a manifest: `MaxManifestWait` from then covers its wait in
the line and its polling of the lease. Passing it in the line removes the waiter, which fails with the existing
`TimeoutException` ("held by another upload for longer than MaxManifestWait ... Nothing of the document was
committed."); the waiters behind it move up. Cancellation removes the waiter at once with `OperationCanceledException`
(FR-003). A turn handed to a waiter that has just timed out or been cancelled passes straight on.

**Rationale**: one setting, one meaning for the developer: how long an upload may wait for a manifest.

**Alternatives considered**: a separate `MaxQueueWait` (a second setting for the same question).

## R3. Retries between processes are spread at random ("equal jitter")

**Decision**: the lease retry keeps doubling from 250 ms to 2 s (spec 003, R6), but each wait is drawn uniformly
between half the step and the whole step: 125-250 ms, 250-500 ms, ... 1-2 s. The random source is internal on
`AzureDataExplorerClientOptions`, beside `TimeProvider`, so tests replace both (FR-005).

**Rationale**: two waiting processes no longer retry in step, and a waiter sometimes tries just after a release. Half
the step as a floor keeps the calls per wait bounded, as today. The SDK cannot do better without a queue in Blob
Storage (out of scope); the README says how a pipeline serializes a scope (R4).

**Alternatives considered**: "full jitter" (0 to the step: more calls, no better odds for one waiter); decorrelated
jitter (no real gain with one or two waiters); the holder pausing before it leases again (slows every
single-uploader case, the normal one).

## R4. One scope, one consumer: the README's advice

**Decision**: Forestry.ADX's README, "Uploads at the same time", says uploads of one scope from several processes at
once are not supported, and shows the event-driven shape: a document's blob is created, an event is queued, a handler
uploads it; the queue hands one scope to one consumer at a time, for example a queue's sessions keyed by the scope
(for Harvesting with `forestry-ai`: the contract and the machine user id). Inside one handler process, R1 lines uploads
up.

**Rationale**: the measurement (R6) shows a scope's documents come a median of an hour apart; an upload takes
seconds. A pipeline that keeps a scope on one consumer never waits.

**Alternatives considered**: a distributed lock (out of scope); naming one Azure service (the README gives the
pattern, examples in brackets).

## R5. Where an upload's time goes: `UploadResult.Timings`

**Decision**: `UploadResult.Timings`, an `UploadTimings` with the time an upload spent in each phase, measured with the
client's `TimeProvider`:

| Phase | From | To |
|---|---|---|
| `ManifestWait` | asking for a manifest | holding its lease (line and lease) |
| `ManifestRead` | holding the lease | the manifest read |
| `BlockUploads` | each block's request | its response |
| `Reading` | the upload's start | the end of the document, less the three above |
| `Commit` | the first block list | the last |
| `ManifestSave` | the renewal before the save | the last save |
| `Release` | the first release | the last |
| `Total` | the upload's start | its end |

The phases partition the upload, so they add up to `Total` (SC-005, within rounding). The upload sample prints them;
quickstart records them on the real cluster.

**Rationale**: a value the caller has, testable with the fake clock, portable (a record of durations); the sample can
show it. The T057 question (12-15 s a document) needs exactly this split.

**Alternatives considered**: `Activity` spans (needs a listener to see anything; can come later, the phases are the
same); event counters (aggregates, not one upload).

## R6. How often machines send documents: a sample that measures

**Decision**: a new sample, `samples/stanford/transfers`, measures the masked documents and prints Markdown tables:

- **Per message** (Harvesting, Forwarding, Harvesting quality): documents; scopes (contract × machine user id); contracts with more than
  one machine; the time between consecutive documents of a scope: median, 25th, 75th and 90th percentile, under 1
  minute, under 5 minutes; each scope's median, as a range; documents by hour of day and by weekday.
- **What is read**: each document's `CreationDate` (with its offset), and its machine: the `MachineUserID`, or the
  `MachineKey` where there is none (210 of 217 Forwarding documents have no `MachineUserID`), read with Forestry.Xml's
  `Utf8XmlReader` from the start of the document until both are found. The contract is the samples' folder
  (`documents/<contract>/<message>/`): 36 Harvesting and 7 Forwarding documents have no `ContractNumber`.
- **Time**: gaps between instants (offsets respected); hours and weekdays as written (the machine's local time).
- **Percentiles**: nearest rank on the sorted gaps; minutes rounded to whole minutes, hours to one decimal.
- **Edge cases**: a document without a creation date is counted and listed, not measured; two documents with one
  creation time give a gap of 0.

The tables sit in the READMEs between markers (`<!-- transfers:harvesting -->` ... `<!-- /transfers -->`):

| README | Tables |
|---|---|
| `samples/stanford/README.md`, new "How often machines send documents" | all three |
| Forestry.StanForD.Harvesting's README | Harvesting |
| Forestry.StanForD's README | Forwarding and Harvesting quality, until each has a package of its own |

`dotnet run --project samples/stanford/transfers/src -- --update` rewrites them; a test runs the measurement and
fails, naming the README and the table, when one differs (FR-010). Each README says the date, the 515 documents of 8
contracts (January to March 2026), that the numbers are not the industry's average, and how to run it again.

**Rationale**: the developer: the information is not in circulation in the industry and must be relayed, from a
measurement, not hand-copied numbers. A sample, not an SDK feature: it measures documents, not uploads. Forestry.Xml's
reader is the SDK's own and stops early; deserializing whole documents into telemetries would take minutes, and
Forwarding and Harvesting quality have no telemetries yet.

**Alternatives considered**: a test only (no tool to print or update the tables); reading with `XDocument` (loads
whole documents, up to 22 MB each); the creation time from file names (minute resolution, and see R7).

## R7. The upload sample in creation-time order

**Decision**: the samples' document finder (`HarvestingDocuments.Find`) orders by each document's creation time read as
in R6, then by name. The upload sample keeps uploading one document at a time, and gains `--parallel <n>` to upload up
to n documents at once in one process (quickstart step 5).

**Rationale**: ordering by file name is wrong today: `2026-01-27-1605-2.fpr.gz` sorts before
`2026-01-27-1605.fpr.gz` (`-` before `.`), so a second document of a minute goes before the first. The first copy wins
in a manifest, so order matters.

**Alternatives considered**: fixing the name sort (still minute resolution); renaming the samples (masked history
stays as is).

## R8. Tests

**Decision**: in memory with the fake Blob Storage and the fake clock, as spec 003: line order with three and twenty
uploads (SC-001), timeouts and cancellation in the line, idle names removed (a count of lines after the uploads),
jitter bounds with a fixed random source, timings adding up. The transfers sample's tests run on the masked samples
(the README tables, the edge cases on two small fixtures). The upload sample's test checks creation-time order on two
documents whose names disagree.

**Rationale**: A3: no network, no sleeps. C5: shells first, reviewed.
