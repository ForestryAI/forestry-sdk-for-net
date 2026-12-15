---

description: "Task list for uploads of one scope waiting in order, and machine transfer times (ADX spec 004)"
---

# Tasks: Uploads of one scope wait in order

**Input**: Design documents from `specs/004-manifest-waiting/` (plan.md, spec.md, research.md R1-R8, data-model.md,
contracts/public-api.md, quickstart.md); `.specify/memory/constitution.md` 1.2.2.

**Prerequisites**: the research agreed by the developer (2026-12-15, 06b1d83): the line is a `LinkedList` of
non-generic `TaskCompletionSource` per manifest name (R1); the line has no deadline, `MaxManifestWait` counts only the
wait for another process's lease (R2); equal jitter (R3); the README loop plus a setup guide (R4); generic phase names
(R5); morning, afternoon and off-hours (R6); `--parallel` in the upload sample (R7).

**Board**: #219 (feature), with story issues #224 (setup), #225 (US1), #226 (US3), #227 (US2), #228 (US4) and #229
(US5), posted 2026-12-15. Each story issue's Architecture carries its scope and
decisions, and its checklist mirrors the story's tasks here.

**Tests**: Required (constitution C5). In every story phase: test shells first, one per acceptance scenario, contract
row or edge case; then a **test review gate** (the developer reviews the shells before any code); then
implementation. A story's shells may not compile until its implementation declares the surface they call.

- **Where tests live** (plan): Forestry.ADX's `test/ManifestQueueTests.cs` (new), `LeaseTests.cs`, `TimingTests.cs`
  (new), `ReadmeTests.cs`; the samples' `transfers/test/` (new) and `upload/test/UploadSampleTests.cs`; shared helpers
  in `test/Fixtures/`.
- **Every test** uses `// Arrange`, `// Act`, `// Assert` comments (A3) and checks one behaviour.
- **No network, no sleeps** (A3): Blob Storage is `Fixtures/FakeBlobStorage.cs`; waits run on the `FakeTimeProvider`;
  jitter on a fixed random source.
- **Masked samples only** (A4): the samples' tests read `samples/stanford/documents`; Forestry.ADX's tests use test
  telemetries of their own.
- **Every commit builds** except between a story's shells and its implementation.
- **Harvesting tests run alone**, never in parallel with other test projects.
- **Who writes the code**: the developer reviews each gate; Claude implements.

**Organization**: Phases by user story: US1 and US3 (P1), then US2 and US4 (P2), then US5 (P3). US1 before US2:
jitter changes the lease wait US1 moves behind the turn. US3 before US4: both order documents by creation time, read
with the scope reader of Phase 1. US5 last: it measures the phases US1 and US2 change.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: The user story the task belongs to (US1-US5)
- Paths are relative to `sdk/` unless they start at the repository root (`samples/`, `README.md`)

## Not in this slice

- Handing the saved manifest to the next waiter (R1, "Later"); reading manifests forward-only (#216).
- A distributed lock or a queue in Blob Storage; `UploadManyAsync` (R4).
- MOM documents (R6); hour-by-hour or weekday tables.
- Renaming the internal Blob Storage code to the generic terms (R5).
- Releasing any package.

---

## Phase 0: Confirmation and setup

- [x] T001 Developer confirms research R1-R8 (C6); any change goes into research.md, data-model.md and the contract first (2026-12-15: R1-R8 confirmed, R2, R5 names, R6 time of day and R7 revised; 06b1d83)
- [x] T002 [P] Spec consistency before code: in `azure/Forestry.ADX/specs/004-manifest-waiting/spec.md`, the measured section, US3, US2 scenario 2, US5 and the Key Entities say morning, afternoon and off-hours, the README loop and setup guide, and the phase names; quickstart's automated line says no deadline in the line (2026-12-15: done with the tasks)
- [x] T003 Post the story issues under #219 (US1-US5, plus this setup), each standing alone: Architecture with the story's scope and decisions (R1-R8), a checklist mirroring its tasks here; link them from #219's story checkboxes and record their numbers in this file's **Board** line (2026-12-15: #224-#229 posted, linked from #219)

---

## Phase 1: Foundational (blocks US3 and US4)

**Purpose**: one reader of a document's start, shared by the transfers sample (US3) and the document finder (US4).

- [x] T004 Create the transfers sample's projects: `samples/stanford/transfers/src/Forestry.Samples.StanForD.Transfers.csproj` (console, references Forestry.Xml, as `samples/stanford/upload/src/Forestry.Samples.StanForD.Upload.csproj` does its packages) and `samples/stanford/transfers/test/Forestry.Samples.StanForD.Transfers.Tests.csproj` (xUnit, with a `.runsettings` as `upload/test`); add both to `samples/stanford/Forestry.Samples.StanForD.slnx` (2026-12-15: done; the source project builds alone, linking `DocumentScope.cs` comes with T007; the test project copies `Fixtures/` to its output)
- [x] T005 Test shells for the scope reader in `samples/stanford/transfers/test/DocumentScopeTests.cs`: reads `CreationDate` with its offset; reads `MachineUserID`, its `agency` attribute or not; falls back to `MachineKey` when there is no `MachineUserID`; reads the first `ContractNumber`, also when it comes after the machine; stops reading once all three are found (a document cut after them reads); a document without a creation date gives none; a `.gz` document is read through decompression. Fixtures are small masked XML files in `samples/stanford/transfers/test/Fixtures/` (2026-12-15: 10 cases on 6 fixtures of made-up values, plus one over all 515 masked samples; **corrected at this step**: every masked document has a `ContractNumber` and a `MachineUserID` (the earlier count matched only elements without attributes), so the contract is the document's first `ContractNumber`, as the upload client's scope, not the folder: 6 of 515 documents name another contract than their folder; `ContractNumber` can come about 140 KB into a Harvesting document; spec, research R6 and T007, T014, T017 corrected)
- [x] T006 Test review gate: the developer reviews T005's shells (2026-12-15: approved, after renaming `DocumentHeader` to `DocumentScope`: it gives a scope and a creation time; "header" only said where it reads)
- [x] T007 Implement `samples/stanford/shared/DocumentScope.cs` (R6): `DocumentScope.Read(string path)` returning creation time (`DateTimeOffset?`), contract (the first `ContractNumber`) and machine (`MachineUserID`, else `MachineKey`), read with Forestry.Xml's `Utf8XmlReader` from the start of the document until all three are found; linked into the transfers, harvesting and upload projects (`<Compile Include="../../shared/DocumentScope.cs" Link="..." />`) (2026-12-15: done; `DocumentScope(Contract, Machine, Created)`, a record; reads the decompressed stream in 16 KB chunks, each chunk's reader resuming from the last one's `ReaderState` and keeping the bytes of a token cut at the chunk's end; an attribute's value (`agency`) is skipped; values trimmed; stops once the creation date, first contract number and machine user id are found, else reads to the end for the machine key; linked into the transfers sample now, into the harvesting and upload samples with T032, where they first use it; 10 passed, the 515 masked samples in about a second)

**Checkpoint**: `dotnet test samples/stanford/transfers/test` passes T005.

---

## Phase 2: User Story 1 - Uploads in one process wait in order (Priority: P1) 🎯 MVP

**Goal**: uploads of one client waiting for the same manifest hold it one at a time, first come first served, with no
deadline in the line (R1, R2).

**Independent Test**: in memory, several uploads of one scope started together in one client all complete, in the
order they asked, with the right counts, and only the head of the line calls Blob Storage.

### Tests for User Story 1

- [x] T008 [P] [US1] Test shells in `azure/Forestry.ADX/test/ManifestQueueTests.cs`, one per scenario and edge case: three uploads of one scope hold the manifest in the order they asked and all succeed (scenario 1); twenty uploads of one scope all succeed in order with the default `MaxManifestWait` (SC-001); an upload behind uploads taking longer than `MaxManifestWait` in all still succeeds (scenario 2, R2); cancellation in the line leaves at once with `OperationCanceledException`, nothing committed, the next not delayed (scenario 3, FR-003); a turn handed to a waiter just cancelled passes to the next; uploads of two scopes never wait for each other (scenario 4); while one upload holds, the waiters make no Blob Storage calls (the fake counts lease calls); a holder that fails still passes the turn on; no line remains once the uploads finish (FR-004, an internal count of lines) (2026-12-15: 12 cases, 9 with uploads in one shared client and 3 on the line alone; a `Pause` fixture holds an upload at its second telemetry while it keeps the manifest; `IdentifiedUploads.SharedClient` stands for one process, `StartAsync` without a client still gives each upload a client of its own, as separate processes; the waiters' no-calls case also means the manifest is created after the turn, not before; **proposed for the gate**: two uploads of one client taking two scopes in opposite orders would wait forever in a line without a deadline, so an upload already holding a manifest waits in the line only up to `MaxManifestWait`, one with none waits without a deadline)
- [x] T009 [P] [US1] Test shell in `azure/Forestry.ADX/test/LeaseTests.cs`: a lease held by another client (the fake) past `MaxManifestWait` fails with `TimeoutException` naming the manifest and saying another process held it, and the wait counts from the turn, not from asking (R2, FR-002); update the existing timeout test's expected message (2026-12-15: the timeout test also asserts "another process"; a new case waits 20 s in the line with `MaxManifestWait` 5 s, then meets 3.75 s of contention from "another process" (four refused acquires), and succeeds)
- [x] T010 [US1] Test review gate: the developer reviews T008-T009 (2026-12-15: approved, with the rule that an upload already holding a manifest waits in the line only up to `MaxManifestWait`; written into R1's limit)

### Implementation for User Story 1

- [x] T011 [US1] Implement internal `ManifestQueue` in `azure/Forestry.ADX/src/ManifestQueue.cs` (R1): `Dictionary<string, Line>` under one lock, `Line { bool Held; LinkedList<TaskCompletionSource> Waiters }`; `ValueTask TakeTurnAsync(string name, CancellationToken)` (a line not held is taken at once, nothing allocated; otherwise a waiter created with `TaskCreationOptions.RunContinuationsAsynchronously` is appended and awaited; cancellation removes its node); `void PassTurn(string name)` (the first waiter whose `TrySetResult()` succeeds gets the turn; none left clears `Held` and removes the line); an internal `Count` of lines for tests (2026-12-15: done; a line's presence in the dictionary means it is held, so `Line` holds only its waiters; `TakeTurnAsync(name, deadline, time, token)`, the deadline a `CancellationTokenSource` on the client's clock linked with the caller's token; leaving takes the lock, removes the node and cancels the waiter only if it is still in the line, so a waiter is either cancelled or given the turn, never both)
- [x] T012 [US1] Use the queue in `azure/Forestry.ADX/src/ManifestLeases.cs`: `AcquireAsync` takes the turn, then leases; `MaxManifestWait` starts at the turn (R2); the timeout message says another process held the manifest and nothing of the document was committed; `ReleaseAsync` releases the lease, then passes the turn, in a `finally` so a failed or cancelled upload passes it too; a turn taken but never leased (cancelled, timed out) is passed on; XML docs updated (2026-12-15: done; the manifest is now created after the turn; turns taken are recorded and passed on in `ReleaseAsync`'s `finally`, after the leases are released, whatever the outcome; an upload already holding a manifest waits in the line up to `MaxManifestWait` (gate rule), its `TimeoutException` saying another upload of this client held it; the lease timeout's message says another process and that this client's uploads were not the cause)
- [x] T013 [US1] The client owns one `ManifestQueue` and hands it to every `ManifestLeases` in `azure/Forestry.ADX/src/AzureDataExplorerClient.cs` (2026-12-15: done; `AzureDataExplorerClient.Queue`, internal; 170 passed in Forestry.ADX (three runs), 94 in Forestry.ADX.StanForD, 13 in the upload sample. One shell changed after the gate: in the opposite-order case both uploads join each other's line at the same test-clock instant and may both time out, so it asserts, as spec 003's cross-process test, that at least one times out and nothing stays leased or lined up)

**Checkpoint**: `dotnet test azure/Forestry.ADX/Forestry.ADX.slnx` passes, with spec 003's tests unchanged except T009's message.

---

## Phase 3: User Story 3 - How often machines send documents (Priority: P1)

**Goal**: a repeatable measurement of the masked samples, its tables in the READMEs, and a test that fails when they
drift (R6).

**Independent Test**: run the measurement; it prints the tables the READMEs show; change a README's table and a test
fails naming it.

### Tests for User Story 3

- [x] T014 [P] [US3] Test shells in `samples/stanford/transfers/test/TransferTests.cs`: per message, documents, scopes (the document's contract × machine, as the upload client's) and contracts with more than one machine; gaps between consecutive documents of a scope, offsets respected; percentiles by nearest rank on the sorted gaps; minutes rounded to whole minutes, hours to one decimal; gaps under 1 and under 5 minutes; each scope's median as a range; shares in the morning (06-12), the afternoon (12-18) and off-hours (18-06) by the hour as written; a document without a creation date counted and listed, not measured; two documents with one creation time give a gap of 0 (2026-12-15: 13 cases in `TransferTests.cs`, on documents in memory and in a temporary samples layout (`TemporaryDocuments`): finding (message from the folder, `.xml` with a `.gz` twin skipped, the contract the document names); counting; gaps within a scope only, between instants; nearest rank on 1-10 minutes gives 3, 5, 8, 9; under 1 and under 5 minutes; equal times a gap of 0; undated counted and listed; morning/afternoon/off-hours by the hour as written; durations rounded to whole minutes first, then under 60 in minutes, else hours to one decimal (59.6 min is "1.0 h"). Surface: `StanForDKind` (named `Message` in the shells, renamed by the developer), `TransferDocument`, `TransferMeasurement.Find`/`Measure`, `TransferSummary`, `TransferTables.Duration`)
- [x] T015 [P] [US3] Test shells in `samples/stanford/transfers/test/ReadmeTableTests.cs`, one per table: the samples README's Harvesting, Forwarding and Harvesting quality tables, Forestry.StanForD.Harvesting's Harvesting table, Forestry.StanForD's Forwarding and Harvesting quality tables each equal the measurement of `samples/stanford/documents`; a mismatch names the README and the table (FR-010); a README without its markers fails (2026-12-15: 10 cases in `ReadmeTableTests.cs`: the six README tables equal the measurement; a drifted table names the README and its markers; missing markers say which; `Replace` keeps the rest; a table's basis comes from the documents ("2 documents of 2 contracts, January to March 2026"), says not an industry average and how to run again, and has **no date of the run**, so it changes only when the documents do (research R6 updated). Surface: `TransferTables.Write`/`Difference`/`Replace`)
- [x] T016 [US3] Test review gate: the developer reviews T014-T015 (2026-12-15: approved, with no date of the run in a table's basis)

### Implementation for User Story 3

- [x] T017 [US3] Implement the measurement in `samples/stanford/transfers/src/TransferMeasurement.cs`: finds documents as `documents/<contract>/<message>/` (contract from the document, R6; message from the folder `harvesting`, `forwarding`, `harvesting-quality`; `.hpr`, `.fpr`, `.hqc`, gzipped or not, an `.xml` with a `.gz` twin skipped as `HarvestingDocuments.Find` does), reads each with `DocumentScope`, computes T014's figures (2026-12-15: done; `StanForDKind` (renamed from `Message` by the developer, as `IsDocument` to `IsStanForDDocument`), `TransferDocument`, `TransferSummary`; `Find` reads each document's `DocumentScope`; gaps per scope by instant; nearest rank; shares by the hour as written)
- [x] T018 [US3] Implement the tables in `samples/stanford/transfers/src/TransferTables.cs`: Markdown per message, with its basis line (documents and contracts, the months covered, no date of the run, a sample and not an industry average, no country or company, how to run again); replacing the text between `<!-- transfers:<message> -->` and `<!-- /transfers -->` (2026-12-15: done; a basis line (kind, documents, contracts, months, not an industry average, the command), then a two-column table; `Difference` names the README and the markers, with the expected and found tables; `Replace` keeps the README's line endings)
- [x] T019 [US3] `samples/stanford/transfers/src/Program.cs`: `--documents <folder>` (default the samples' folder), prints the tables; `--update` rewrites them in the READMEs (2026-12-15: done; the documents default to the repository's `samples/stanford/documents`; `--update` rewrites only READMEs that change)
- [x] T020 [US3] Add the sections and markers, then run `--update`: `samples/stanford/README.md` new "How often machines send documents" (all three, with R6's caveats: sending is not working, MOM later); `stanford/Forestry.StanForD.Harvesting/README.md` (Harvesting); `stanford/Forestry.StanForD/README.md` (Forwarding and Harvesting quality) (2026-12-15: done; samples README "How often machines send documents" before "Running the Harvesting sample", with what a scope is, sent is not worked (MOM), a narrow picture, measured not copied; Harvesting README "How often harvesters send documents" before "Duplicates across documents"; StanForD README "How often machines send documents" before "Scope"; tables written by `--update`. With the contract read from each document, Harvesting has 9 contracts (a document names one with no folder of its own) and the months run January to April)
- [x] T021 [US3] Make sure CI runs the transfers tests: the samples solution is built and tested in `.github/workflows/ci.yml` (add the project if the workflow lists projects) (2026-12-15: CI already builds and tests `samples/stanford/Forestry.Samples.StanForD.slnx`, which now holds the transfers projects. The whole contracts' `.gz` documents are ignored by git, so the README drift test and the 515-document check are `[WholeSamplesTheory]`/`[WholeSamplesFact]`: run on the developer's machine, skipped in CI, as Forestry.StanForD.Harvesting's tests on whole documents. 36 passed locally; Forestry.StanForD 34 passed)

**Checkpoint**: `dotnet test samples/stanford/transfers/test` passes; the READMEs show the tables.

---

## Phase 4: User Story 2 - Uploads in several processes are spread (Priority: P2)

**Goal**: jitter on lease retries (R3); the README's advice and loop, and the setup guide (R4, FR-014).

**Independent Test**: with a fixed random source, retries fall within their bounds and are not all equal; the README
loop is a test.

### Tests for User Story 2

- [x] T022 [P] [US2] Test shells in `azure/Forestry.ADX/test/LeaseTests.cs`: each retry waits between half the pause and the pause (125-250 ms, 250-500 ms, ... 1-2 s) with a fixed random source; retries are not all equal; the total stays within `MaxManifestWait` (scenario 1) (2026-12-15: 3 cases in `LeaseTests.cs`, replacing spec 003's fixed-schedule test (250, 500, 1000, 2000 ms): with a fixed random source `SequenceRandom(0, 0.999, 0.5, 0, 0.999)` the waits are 125, 500, 750, 1000 and 2000 ms; with a seeded `Random` each wait is within half the pause and the pause and the 2 s waits are not all equal; with the whole pause every time, the last wait is cut so the upload gives up at `MaxManifestWait`. The clock moves in 10 ms steps, so bounds allow -15/+30 ms. `IdentifiedUploads.Random` sets the clients' source)
- [x] T023 [P] [US2] Test shell in `azure/Forestry.ADX/test/ReadmeTests.cs`: the README's parallel loop (R4) runs against the fake storage and uploads every document (2026-12-15: `Readme_ManyDocuments_ItShould_UploadThemAllInParallel` in `ReadmeTests.cs`: 20 documents of two sensors (two scopes) in a temporary folder, the README's `Parallel.ForEachAsync` loop with 8 at once in one client; 60 readings stored, 30 keys in each manifest. Its `// README: many documents` block is checked word for word against the README by the existing test, which fails until T027)
- [x] T024 [US2] Test review gate: the developer reviews T022-T023 (2026-12-15: approved)

### Implementation for User Story 2

- [x] T025 [US2] Internal `Random` on `azure/Forestry.ADX/src/AzureDataExplorerClientOptions.cs` beside `TimeProvider` (internal setter, `Random.Shared` by default); `FakeBlobStorage.CreateOptions()` in `azure/Forestry.ADX/test/Fixtures/FakeBlobStorage.cs` sets a seeded one (2026-12-15: done; `AzureDataExplorerClientOptions.Random`, internal, default `Random.Shared` (thread-safe, shared by the client's uploads); the fake storage's `UseClock` seeds it with 219 so every test run waits the same)
- [x] T026 [US2] Equal jitter in `azure/Forestry.ADX/src/ManifestLeases.cs`: each wait drawn uniformly between half the pause and the pause, the step still doubling from `FirstRetry` to `LongestRetry`; XML docs say so (2026-12-15: done; in `ManifestLeases`, each wait is `pause / 2 + pause / 2 * NextDouble()`, still cut to what is left of `MaxManifestWait`; the pause (`FirstPause`, `LongestPause`, named "step" until the developer's review) doubles from 250 ms to 2 s as before)
- [x] T027 [US2] `azure/Forestry.ADX/README.md` "Uploads at the same time": one scope from several processes at once is not supported; the event-driven shape (blob created, event queued, handler uploads; one consumer per scope, for example queue sessions keyed by contract and machine user id); the parallel loop (T023); several processes are safe when each owns whole contracts; a link to the setup guide (2026-12-15: done; rewritten as: a scope is the unit that waits; in one client a line, no deadline, except up to `MaxManifestWait` for an upload already holding a manifest; between processes the jittered retries and the "another process" timeout; the loop; several processes by whole scopes; the event-driven shape with queue sessions by scope, linking the transfer tables; a link to the setup guide. `MaxManifestWait`'s row in Options updated. The README example count is now 6)
- [x] T028 [US2] Setup guide `samples/stanford/upload/README.md` "Loading many documents": creating the resources and the external tables, scopes and why order matters, `--parallel`, several processes by contract, reading the timings (filled in with US5), deleting the resource group afterwards; `samples/stanford/README.md` "Running the upload sample" links to it (2026-12-15: done; resource group, storage account, container and role with `az`; the cluster and `Harvesting.kql`; scopes and why oldest first; `--parallel` (lands with US4, T032); several processes by `--contract`; a query; `az group delete`. The timings section waits for US5 (T040). `samples/stanford/README.md` links to it)

**Checkpoint**: `dotnet test azure/Forestry.ADX/Forestry.ADX.slnx` passes.

---

## Phase 5: User Story 4 - The upload sample and the real-cluster check (Priority: P2)

**Goal**: documents in creation-time order; `--parallel <n>` in one client (R7); quickstart's cases.

**Independent Test**: the sample's tests upload in creation-time order and over two contracts in parallel.

### Tests for User Story 4

- [x] T029 [P] [US4] Test shells in `samples/stanford/upload/test/UploadSampleTests.cs`: two documents whose names and creation times disagree (`...-1605-2` before `...-1605` by name) are uploaded in creation-time order (scenario 1); `--parallel 4` over two contracts uploads every document with the same counts as `--parallel 1`; `--parallel` defaults to 1 (2026-12-15: 3 cases plus 2 wrong-option rows in `UploadSampleTests.cs`: two copies of a committed masked document, `...-1605-2` created at 16:05:50 and `...-1605` at 16:05:10, print in creation-time order; `--parallel 4` over the committed contracts gives the same blobs, the same per-document output (each document's lines together) and the same totals as one at a time; `UploadSample.DefaultParallel` is 1; `--parallel 0` and `--parallel many` exit with 2. The upload project gains `InternalsVisibleTo` for its tests, to find the committed document)
- [x] T030 [P] [US4] Test shell in `samples/stanford/harvesting/test/HarvestingSampleTests.cs`: `HarvestingDocuments.Find` orders by creation time, then by name (2026-12-15: 4 cases in a new `HarvestingDocumentsTests.cs` on small made-up documents in a temporary folder: names and creation times disagreeing; across contracts by the instant (09:30+03:00 before 08:00+01:00); the same time by name; a document without a creation date last. The harvesting project gains `InternalsVisibleTo` for its tests. 3 fail on today's name order, the tie by name already passes)
- [x] T031 [US4] Test review gate: the developer reviews T029-T030 (2026-12-15: approved)

### Implementation for User Story 4

- [x] T032 [US4] `samples/stanford/harvesting/src/HarvestingDocuments.cs`: link `../../shared/DocumentScope.cs` into the harvesting and upload projects; `Find` orders by `DocumentScope`'s creation time, then by name (documents without one last) (2026-12-15: done; `DocumentScope.cs` linked into the harvesting and upload projects; `Find` reads each document's creation time and orders by the instant, then file name, then contract/name, documents without one last; 4 order tests pass)
- [x] T033 [US4] `samples/stanford/upload/src/UploadSample.cs` and `Program.cs`: `--parallel <n>` (default 1) uploads with `Parallel.ForEachAsync` and `MaxDegreeOfParallelism = n` over the ordered documents in one client; output per document stays readable (one line per finished document) (2026-12-15: done; `--parallel <n>`, `DefaultParallel` 1, `Parallel.ForEachAsync` over the ordered documents in one client; each document's lines gathered in a `StringWriter` and printed together when it ends; the first failure stops the rest (documents under way print "stopped after another document failed"), exit 1. The parallel test copies only the committed `.xml` documents to a temporary folder: on the developer's machine the `.gz` whole contracts made it take minutes; 18 passed in 6 s)
- [x] T034 [US4] `specs/004-manifest-waiting/quickstart.md` step list (FR-013): two contracts at the same time (no waiting), one contract with `--parallel` in one process (in order, no timeout), one contract from two processes (not supported, recorded); `samples/stanford/README.md` documents `--parallel` (2026-12-15: done; the quickstart's steps were already written at research; step 1 now says one scope with `--parallel 20` goes in the line in the order the documents reach their first stem, close to creation-time order, not exactly; step 4 names the expected `TimeoutException`. `samples/stanford/README.md`: `--parallel` in the options, and both samples' order is by the creation time in each document)

**Checkpoint**: run the upload tests (and the Harvesting tests alone).

---

## Phase 6: User Story 5 - Where an upload's time goes (Priority: P3)

**Goal**: `UploadResult.Timings` (R5, contracts/public-api.md).

**Independent Test**: with the fake clock, each phase has its expected duration and the phases add up to `Total`.

### Tests for User Story 5

- [x] T035 [P] [US5] Test shells in `azure/Forestry.ADX/test/TimingTests.cs`, one per phase with the fake clock advancing in the fake storage: `DocumentWait` (behind another upload of the client), `IdentificationContention` (a lease held by "another process"), `IdentificationLoad`, `MetricUploads` (sum over blocks), `MetricCommit`, `IdentificationSave` (zero when nothing is saved), `IdentificationRelease`; without an identification the identification phases and `DocumentWait` are zero; the phases add up to `Total` (SC-005) (2026-12-15: 7 cases in `TimingTests.cs`. The fake storage gains `Slow(call, duration, blob, leaseAction)`: a call takes that long on the test clock before it is answered; the clock moves in 10 ms steps, so a phase is checked within 40 ms. Identification phases: manifest read 400 ms, save 500 ms, release 100 ms; metric phases: 200 ms a block summed over blocks, commits 300 ms each, between one list and all; `DocumentWait` at least the 1 s the first upload of one client spends committing, zero for the first; contention with a 3 s lease held by another process, 3-5 s with the jittered pauses; without an identification the identification phases and `DocumentWait` are zero; a manifest not saved has no save time; every phase non-negative and all adding up to `Total` exactly, with `MetricSerialization` the remainder)
- [x] T036 [P] [US5] Test shell in `samples/stanford/upload/test/UploadSampleTests.cs`: the sample prints each document's timings (2026-12-15: `RunAsync_ItShould_PrintEachDocumentsTimings`: each document's last line is `  Timings: <n> ms in all; document wait <n>, identification contention <n>, identification load <n>, metric serialization <n>, metric uploads <n>, metric commit <n>, identification save <n>, identification release <n>`, milliseconds; compiles now, fails until T040)
- [x] T037 [US5] Test review gate: the developer reviews T035-T036 (2026-12-15: approved)

### Implementation for User Story 5

- [x] T038 [US5] `UploadTimings` in `azure/Forestry.ADX/src/UploadResult.cs` as contracts/public-api.md: sealed, `init` `TimeSpan` members `DocumentWait`, `IdentificationContention`, `IdentificationLoad`, `MetricSerialization`, `MetricUploads`, `MetricCommit`, `IdentificationSave`, `IdentificationRelease`, and `Total` "the sum of the others"; the data model's rules quoted in the XML docs ("zero without an identification", "summed over the document's scopes", "zero when nothing is saved", "sum over blocks"); `UploadResult.Timings` (2026-12-15: done; `UploadTimings` sealed with `init` members and `Total` computed as their sum; `UploadResult.Timings { get; internal set; }`, set after the release so every phase is in)
- [x] T039 [US5] Measure with the client's `TimeProvider`: the turn and lease waits and the load in `ManifestLeases.cs`, block requests in `TelemetryBlockOperations.cs`, commit, save and release in `AzureDataExplorerClient.cs`; `MetricSerialization` is the reading loop less the other phases before the commit (2026-12-15: done; an internal `UploadClock` per upload adds each phase's time on the client's `TimeProvider`: the turn (`DocumentWait`), the manifest's creation and lease loop (`IdentificationContention`), its read (`IdentificationLoad`), each block (`MetricUploads`), the commits (`MetricCommit`), each saved manifest's renewal and save (`IdentificationSave`, only when saved), the release (`IdentificationRelease`); `MetricSerialization` is the rest, the renewal before the commits included. Two fixes to the approved shells: the fake's `Slow` gained a `header` filter, since a manifest's creation is a Put Blob too and only its save carries `x-ms-lease-id`; the contention tests seed a readable manifest before `Hold`, as the lease tests do. 180 passed)
- [x] T040 [US5] The upload sample prints each document's timings (`samples/stanford/upload/src/UploadSample.cs`); `azure/Forestry.ADX/README.md` gets a short "Where an upload's time goes" with the phases and what each points to; the setup guide (T028) explains reading them (2026-12-15: done; the sample prints `  Timings: <n> ms in all; document wait <n>, ...` as each document's last line; the parallel test compares documents' output without it, since times differ between runs; `azure/Forestry.ADX/README.md` "Where an upload's time goes" (a table of the phases and what a large value points to) before "Documents of your own"; the setup guide shows an example line and how to read it. 19 passed)

**Checkpoint**: `dotnet test azure/Forestry.ADX/Forestry.ADX.slnx` and the upload tests pass.

---

## Phase 7: Polish and the real cluster

- [x] T041 [P] `azure/Forestry.ADX/CHANGELOG.md` and `azure/Forestry.ADX.StanForD/CHANGELOG.md` (if its behaviour changes for callers): an undated "Unreleased" entry with the line, the lease-only deadline, jitter and `UploadResult.Timings`; known issue #219 removed (2026-12-15: done; Forestry.ADX "Unreleased": `UploadResult.Timings` (Features Added), the line in one client (Bugs Fixed, #219), the lease-only `MaxManifestWait`, jitter and the README's loop (Behavior Changes); Forestry.ADX.StanForD notes the dependency. The rc.1 entry's known issue #219 is kept as published: the fix is recorded under Unreleased instead of rewriting a released entry)
- [x] T042 Full local run: Forestry.ADX, Forestry.ADX.StanForD, the samples (Harvesting alone); pack with `-p:Release=true` (2026-12-15: Forestry.ADX 180 passed; Forestry.ADX.StanForD 94 passed (22 min this time, 5-8 min before, the machine busy with other runs); samples solution: transfers 36, Harvesting 11, masking 82 and 1 skipped, upload 19; Forestry.ADX and Forestry.ADX.StanForD pack with `-p:Release=true`, still as 1.0.0-rc.2: the version is set at release)
- [x] T043 Developer runs quickstart's real-cluster steps (a new storage account, deleted afterwards) and Claude records the timings and outcomes in `specs/004-manifest-waiting/quickstart.md` (SC-002, US5 scenario 2) (2026-12-15: done on a new storage account in Sweden Central: steps 1 and 3 passed; step 4 first failed at once on `412 LeaseIdMissing` (T045), then, with the fix, behaved as documented: one process timed out after `MaxManifestWait` naming another process, or both finished taking turns. Timings and outcomes in quickstart.md run 1. The order within a scope under `--parallel` is #230)
- [x] T045 Found at T043: creating a manifest another process holds answers `412 LeaseIdMissing` (Blob Storage checks the lease before `If-None-Match`), which the client took for a refusal, so a second process failed at once instead of waiting. `test/Fixtures/FakeBlobStorage.cs` checks the lease first on Put Blob, as Blob Storage does (ten waiting tests then failed); `src/ManifestOperations.cs` `CreateAsync` takes `412 LeaseIdMissing` as "it exists" (2026-12-15: done; Forestry.ADX 180, Forestry.ADX.StanForD 94 and the upload sample 19 passed; quickstart run 1 and R2 record it; CHANGELOG under Bugs Fixed)
- [x] T044 Spec status to Implemented; #219 and the story issues' checklists synced with this file; PR to main (2026-12-15: spec Implemented, plan Agreed; #219 and #224-#229 synced with this file; PR to main)

---

## Dependencies

```text
Phase 0 ─► Phase 1 (scope)  ─┬─► US3 (transfers) ─► US4 (upload sample order)
                             │
Phase 0 ─► US1 (line) ─► US2 (jitter, README) ─► US5 (timings)
                                                     │
US4 + US5 ─► Phase 7
```

- US1 needs nothing but Phase 0; US2 changes the lease wait US1 places behind the turn.
- US3 and US4 need Phase 1's `DocumentScope`; US4's ordering also uses it.
- US5 measures the phases US1 and US2 settle; T040 fills in the setup guide's timings section from T028.

## Parallel opportunities

- Phase 1 and US1 are independent: the samples' scope reader and the client's line can go side by side.
- Within a story, the test shell tasks marked [P] touch different files.
- T041 can be written while T043 waits for the real cluster.

## Implementation strategy

1. **MVP**: Phase 0, then US1. The in-process line alone fixes starvation for one-process loads and event-driven
   handlers.
2. **The developer's priority**: Phase 1 and US3, so the transfer times reach the READMEs.
3. US2, US4, US5 in order; then the real cluster (T043), which also gives the first timing after the token fix.
