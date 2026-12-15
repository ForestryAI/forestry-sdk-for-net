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

**The line, in code terms** (agreed with the developer 2026-12-15):

```csharp
sealed class Line
{
    public bool Held;                                          // an upload has the turn
    public readonly LinkedList<TaskCompletionSource> Waiters = new();
}
Dictionary<string, Line> lines;                                // one lock guards all lines
```

- **The turn is a signal**: the non-generic `TaskCompletionSource`, no result. Each is created with
  `TaskCreationOptions.RunContinuationsAsynchronously`, so the releasing upload never runs the next one's code on its
  own thread or under the lock.
- **Taking a turn** (`AcquireAsync`): under the lock, a line not held is marked held and the upload goes straight to
  the lease, with nothing allocated; otherwise it appends a waiter and awaits it. With the turn, it leases the blob as
  today, which may still wait for another process (R3).
- **Passing the turn** (`ReleaseAsync`): release the lease first, then under the lock take the first waiter and
  `TrySetResult()`. With no waiter, clear `Held` and remove the line (FR-004).
- **Cancellation and `MaxManifestWait`**: a waiter removes its own node, O(1) in a `LinkedList`, which is why it is not
  an array or `Queue`. A turn handed to a waiter at the moment it is cancelled is not lost: `TrySetResult` returns
  false on a cancelled waiter, and the releaser passes the turn to the next one.

**Later, if R5 shows the read matters**: the waiter could carry the manifest the previous upload just saved, with its
ETag (`TaskCompletionSource<ManifestState>`), so the next upload skips reading about 150 KB. The lease is still
released and taken again (R7 unchanged); an ETag that no longer matches means reading as usual. Not in this spec.

**Alternatives considered**: `SemaphoreSlim` per name (no FIFO guarantee; removing idle ones needs a count anyway);
holding the lease across documents (a lease outliving its upload breaks R7's "released at the end"); one queue per
`ManifestLeases` (per upload: does not line up different uploads).

**Limit, and its rule** (agreed with the developer at US1's test gate, 2026-12-15): two uploads of one client taking
two scopes in opposite orders would each hold one manifest and wait in line for the other, forever, since the line has
no deadline (R2). So an upload that already holds a manifest waits in the line only up to `MaxManifestWait`, then fails
with `TimeoutException` and releases what it holds; an upload holding none (every Harvesting upload: one scope per
document) waits without a deadline.

## R2. `MaxManifestWait` counts only the wait for another process's lease

**Found on a real account (2026-12-15, T043, fixed in T045)**: an upload never reached the wait for another process's
lease. It creates the manifest first, unless it exists (`If-None-Match: *`), and Blob Storage checks the lease before
that condition: a manifest another process holds answers `412 LeaseIdMissing`, not `409 BlobAlreadyExists`. The
client took it for a refusal and failed at once. The create now takes both as "it exists"; the in-memory fake now
checks the lease first, as Blob Storage does.

**Decision** (revised with the developer 2026-12-15): the in-process line (R1) has no deadline. A waiter waits as long
as the documents ahead of it take; only the caller's cancellation token ends that wait (`OperationCanceledException`,
FR-003). `MaxManifestWait` starts when the upload gets its turn and counts only the polling of the lease, which another
process holds. Passing it fails with the existing `TimeoutException`, its message saying the manifest was held by
another process and this client's line was not the cause. A turn handed to a waiter that has just been cancelled passes
straight on.

The two waits differ in whether they can get stuck:

| Waiting for | Can it get stuck? | Ends the wait |
|---|---|---|
| The line: another upload of this client | No: the holder is in this process and releases in a `finally`, done or failed; FIFO gives every waiter its turn | The caller's cancellation token |
| The lease: another process | Maybe: its progress cannot be seen | `MaxManifestWait` |

**Rationale**: live, a scope's documents come about an hour apart and nothing waits. A setup load (create the
resources, load as much as possible, test, delete) uploads many documents at once; with one deadline over line and
lease, the eighth of eight large documents of one scope would time out while nothing is wrong. The deadline is for a
wait that may never end, not a long one. Why a load is slow is answered by the timings (R5: time in line apart from
time on the lease), not by an exception.

**Alternatives considered**: one deadline over line and lease (fails healthy setup loads); a separate `MaxQueueWait`
(a second setting, and the line cannot get stuck); a deadline reset whenever the line moves (more to explain, same
outcome as none in practice).

## R3. Retries between processes are spread at random ("equal jitter")

**Decision**: the lease retry keeps doubling from 250 ms to 2 s (spec 003, R6), but each wait is drawn uniformly
between half the pause and the whole pause: 125-250 ms, 250-500 ms, ... 1-2 s. The random source is internal on
`AzureDataExplorerClientOptions`, beside `TimeProvider`, so tests replace both (FR-005).

The doubling value is called the **pause** (the developer, 2026-12-15: "step" is hard to tie to random waits); the
wait is drawn within it. In the code: `FirstPause`, `LongestPause`.

**Rationale**: two waiting processes no longer retry together, and a waiter sometimes tries just after a release. Half
the pause as a floor keeps the calls per wait bounded, as today. The SDK cannot do better without a queue in Blob
Storage (out of scope); the README says how a pipeline serializes a scope (R4).

**Alternatives considered**: "full jitter" (0 to the pause: more calls, no better odds for one waiter); decorrelated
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

The README also explains loading many documents at once, for testing or trying Forestry AI out:

- A scope is one machine in one contract, read from inside each document; the caller does not need to know scopes
  beforehand.
- **One client in one process is the way to load many documents.** Upload them all with bounded parallelism (for
  example `Parallel.ForEachAsync` over the documents in creation-time order): different scopes upload side by side,
  documents of the same scope line up in the client (R1) and never time out (R2).
- **Several processes are safe when each owns whole contracts** (for example one per contract folder): a scope
  includes its contract, so no scope is shared. Splitting one contract's documents over several processes makes them
  compete for the lease (`TimeoutException` after `MaxManifestWait`).

The README shows the loop (agreed with the developer 2026-12-15); like every README example it is kept in a test so it
compiles (D0):

```csharp
await Parallel.ForEachAsync(documents, new ParallelOptions { MaxDegreeOfParallelism = 8 },
    async (file, ct) =>
    {
        await using Stream stream = File.OpenRead(file);
        await client.UploadAsync(stream, ct);   // the client sorts out scopes and lines
    });
```

Scope is the client's: it reads each document's scope and lines up uploads of the same one. Parallelism is the
caller's: one `UploadAsync` per document, called concurrently. A method taking many documents (`UploadManyAsync`) is
not in this spec: what it returns per document, whether one failure stops the rest and how progress is reported are
questions of their own; a later spec if callers keep writing this loop.

**Two places** (agreed with the developer 2026-12-15): Forestry.ADX's README keeps it short (the loop above, a
sentence on scopes, the one-process-per-contract rule, a link). The detail goes to a setup guide for someone loading
many documents to try analysis out, `samples/stanford/upload/README.md` ("Loading many documents"): create the
resources, the external tables, scopes and why order matters, `--parallel`, several processes by contract, reading the
timings (R5), and deleting the resource group afterwards for cost. The samples README links to it from "Running the
upload sample".

**Alternatives considered**: a distributed lock (out of scope); naming one Azure service (the README gives the
pattern, examples in brackets).

## R5. Where an upload's time goes: `UploadResult.Timings`

**Decision**: `UploadResult.Timings`, an `UploadTimings` with the time an upload spent in each phase, measured with the
client's `TimeProvider`:

| Phase | From | To | Points to |
|---|---|---|---|
| `DocumentWait` | asking for a manifest | the turn in this client's line (R1) | this client's documents ahead of this one |
| `IdentificationContention` | the turn | holding the lease (R2, R3) | another process on the same scope |
| `IdentificationLoad` | holding the lease | the manifest read | manifest size, the provider |
| `MetricSerialization` | the upload's start | the end of the document, less every other phase before the commit | reading the document (deserializing) and writing metrics |
| `MetricUploads` | each block's request | its response | the provider, the network |
| `MetricCommit` | the first block list | the last | the provider |
| `IdentificationSave` | the renewal before the save | the last save | manifest size, the provider |
| `IdentificationRelease` | the first release | the last | the provider |
| `Total` | the upload's start | its end | |

**Names** (agreed with the developer 2026-12-15): generic, in three families (Document, Identification, Metric),
because the same stages happen with other big data providers. Durations are nouns (`MetricCommit`, not "Committed").
`IdentificationRelease`, not "Document released": the metrics are committed before it; what is released is the claim
on the identification. Inside, the Blob Storage code keeps its own names (`ManifestLeases`, lease, manifest blob):
they say what it does in Blob Storage.

The phases partition the upload, so they add up to `Total` (SC-005, within rounding). The upload sample prints them;
quickstart records them on the real cluster.

**Rationale**: a value the caller has, testable with the fake clock, portable (a record of durations); the sample can
show it. T057's 12-15 s a document was mostly a token per request, fixed by #222; with that gone, the split
tells whether the identification (loaded and saved whole per document) is now the largest phase. Worked example:
`Total` 9 s with `DocumentWait` 7 s means nothing is slow, the document waited behind others of its scope;
`IdentificationSave` 3 s on a large manifest means saving it whole per document is the cost, and R1's hand-off is
worth doing.

**Alternatives considered**: `Activity` spans (needs a listener to see anything; can come later, the phases are the
same); event counters (aggregates, not one upload).

## R6. How often machines send documents: a sample that measures

**Decision**: a new sample, `samples/stanford/transfers`, measures the masked documents and prints Markdown tables:

- **Per message** (Harvesting, Forwarding, Harvesting quality): documents; scopes (contract × machine user id); contracts with more than
  one machine; the time between consecutive documents of a scope: median, 25th, 75th and 90th percentile, under 1
  minute, under 5 minutes; each scope's median, as a range; the share of documents sent in the morning (06-12), the afternoon (12-18) and
  off-hours (18-06).
- **What is read**: each document's `CreationDate` (with its offset), its first `ContractNumber` and its
  `MachineUserID` (its `MachineKey` where there is none), read with Forestry.Xml's `Utf8XmlReader` from the start of
  the document until all three are found: the scope the upload client uses. Corrected 2026-12-15 at Phase 1: every
  masked document has a `ContractNumber` and a `MachineUserID` (the earlier count matched only elements without
  attributes); `ContractNumber` can come up to about 140 KB into a Harvesting document; 6 of 515 documents name another
  contract than their folder and count under the one they name. The `MachineKey` fallback stays for others'
  documents.
- **Time**: gaps between instants (offsets respected); morning, afternoon and off-hours by the hour as written (the
  machine's local time).
- **Time of day, not hour by hour or weekday** (the developer, 2026-12-15): 8 contracts are a narrow picture of when
  machines work. Production peaks around midday, rising from 08 and slowing from 16, but goes on at all hours; the
  generic split is what is useful. The bands are 06-12, 12-18 and 18-06 (the developer, 2026-12-15, after the first
  tables, which used 08-12, 12-16 and 16-08). When a document is *sent* is not when the machine *works*: StanForD's MOM message
  (operational monitoring) describes work, and is the better source when samples of it exist (not in this spec).
- **Wording**: the tables name the number of documents and contracts and the months, not a country or company.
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
fails, naming the README and the table, when one differs (FR-010). Each table states its basis from the documents themselves (how many, of how many contracts, which months), that the
numbers are a sample and not an industry average, and how to run it again; no date of the run, so a table changes only
when the documents do (decided writing US3's shells, 2026-12-15; git history dates each change).

**Rationale**: the developer: the information is not in circulation in the industry and must be relayed, from a
measurement, not hand-copied numbers. A sample, not an SDK feature: it measures documents, not uploads. Forestry.Xml's
reader is the SDK's own and stops early; deserializing whole documents into telemetries would take minutes, and
Forwarding and Harvesting quality have no telemetries yet.

**Alternatives considered**: a test only (no tool to print or update the tables); reading with `XDocument` (loads
whole documents, up to 22 MB each); the creation time from file names (minute resolution, and see R7).

## R7. The upload sample in creation-time order, scopes side by side

**Decision** (revised 2026-12-15): the samples' document finder (`HarvestingDocuments.Find`) orders by each document's
creation time read as in R6, then by name. The upload sample gains `--parallel <n>`: one client uploads up to n
documents at once in that order, so different scopes go side by side and one scope's documents line up in the client
(R1, R4's pattern for a load). `--parallel 1`, the default, keeps today's one at a time. Quickstart step 5 loads all
contracts with `--parallel 8` and records that nothing waits past its turn and nothing times out.

**Rationale**: ordering by file name is wrong today: `2026-01-27-1605-2.fpr.gz` sorts before
`2026-01-27-1605.fpr.gz` (`-` before `.`), so a second document of a minute goes before the first. The first copy wins
in a manifest, so order matters. With n > 1, documents of one scope join the line in about the order they started
(each at its first stem); strict order in a scope is `--parallel 1`.

**Alternatives considered**: fixing the name sort (still minute resolution); renaming the samples (masked history
stays as is); grouping documents by scope in the sample (needs each document read twice; the client's line does it).

## R8. Tests

**Decision**: in memory with the fake Blob Storage and the fake clock, as spec 003:

- **Line (R1)**: order with three and twenty uploads of one scope (SC-001); two scopes never wait for each other;
  only the head of the line calls Blob Storage; idle names removed (a count of lines after the uploads); a holder that
  fails still passes the turn on.
- **Deadline (R2)**: a wait in the line longer than `MaxManifestWait` succeeds; cancellation in the line leaves at
  once, and a turn handed to a cancelled waiter passes on; a lease held by "another process" (the fake) past
  `MaxManifestWait` fails with `TimeoutException`, its message naming the manifest and another process.
- **Jitter (R3)**: each wait within half the pause and the pause, with a fixed random source.
- **README (R4)**: the parallel loop is kept in a test, so it compiles and runs against the fake.
- **Timings (R5)**: each phase measured with the fake clock, the phases adding up to `Total` (SC-005).
- **Transfers (R6)**: on the masked samples, the README tables match the measurement; the edge cases (no creation
  date, equal times, no `MachineUserID`) on small fixtures.
- **Upload sample (R7)**: creation-time order on two documents whose names disagree; `--parallel` over two contracts.

**Rationale**: A3: no network, no sleeps. C5: shells first, reviewed.
