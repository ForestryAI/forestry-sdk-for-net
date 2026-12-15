# Quickstart: Uploads of one scope wait in order

## Automated

```powershell
dotnet test sdk/azure/Forestry.ADX/Forestry.ADX.slnx
dotnet test samples/stanford/Forestry.Samples.StanForD.slnx
```

Expected: the line-order, no-deadline-in-the-line, lease-timeout, cancellation, jitter and timings tests pass (Forestry.ADX); the transfers sample's
tables equal the READMEs', and the upload sample orders by creation time (samples).

## How often machines send documents

```powershell
dotnet run --project samples/stanford/transfers/src
```

Expected: the Harvesting, Forwarding and Harvesting quality tables, as in the samples README; `--update` rewrites the READMEs' tables.

## By hand, on a real cluster

Prerequisites as spec 003's quickstart (a container, Storage Blob Data Contributor, `az login`), the container empty.

1. Upload the T057 contract's 20 documents in parallel in one process:
   `dotnet run --project samples/stanford/upload/src -- --container <url> --contract 03687424 --count 20 --parallel 20`.
   Expected: all succeed; 6,024 stems and 16,659 logs committed in all; no timeout. They are one scope, so they go one
   after the other in the client's line, in the order they reach their first stem: close to creation-time order, not
   exactly, with up to 20 started at once.
2. Record each document's timings from the output, and the medians, below.
3. Upload two contracts at the same time from two terminals (`--contract 03687424` and another).
   Expected: both succeed; neither reports waiting for a manifest.
4. Upload one contract again from two terminals at once (not supported). Record what happens; nothing is lost or
   duplicated either way: a `TimeoutException` saying another process held the manifest is the expected failure.

### Run 1 (2026-12-15, a new storage account in Sweden Central, deleted afterwards)

- **Step 3**: passed. 03700739 (1 document) and 03686400 (11 documents, `--parallel 4`) from two terminals at once:
  everything committed, 108 and 873 stems. Neither waited for the other: after each process's first document,
  identification contention was 34-57 ms, one lease call. The first document's contention, 1,750 and 1,160 ms, is the
  process's sign-in: the manifest's creation is its first request and carries the Azure CLI credential's token.
- **Timings** (03686400, one scope, `--parallel 4`): document wait 775-2,123 ms, behind the scope's other documents;
  metric serialization 26-450 ms; identification load about 20 ms and save about 40 ms; metric uploads about 40 ms
  and commit about 37 ms; release about 18 ms. A document's own work is about 0.3 s; saving the whole manifest per
  document is not the cost at these sizes (R5's question).
- **Order**: with `--parallel 4` the documents of 03686400 took the line in the order they reached their first stem,
  not their creation order (2026-01-13-1328 before three documents of 2026-01-12). Nothing was lost; stems in two
  documents became copies in whichever came second.
- **Step 4**: failed at once, not after waiting: `Creating manifest '...' was refused: 412 LeaseIdMissing`, the other
  documents "stopped after another document failed". Blob Storage checks a blob's lease before `If-None-Match`, so
  creating a manifest another process holds answers `412 LeaseIdMissing`, not `409 BlobAlreadyExists`; the client
  took it for a refusal. The in-memory fake checked them the other way round, so no test saw it. Fixed (T045): the
  fake checks the lease first, as Blob Storage does (ten waiting tests then failed), and the create takes
  `412 LeaseIdMissing` as "it exists". Nothing was lost or duplicated.
- **Step 4, again with the fix**: as expected for the unsupported case. In the terminal that lost, the first document
  went through (all copies; identification contention 1,976 ms, mostly the sign-in); the next waited for the lease the
  other process held and gave up after `MaxManifestWait` (30 s): "held by another process for longer than
  MaxManifestWait (00:00:30); this client's own uploads were not the cause". The rest stopped after it. The other
  process held the manifest almost without a gap: its next document takes the lease within milliseconds of the release,
  through its own line, while the waiting process pauses up to 2 s between tries. Jitter spreads waiting processes, it
  cannot beat a hand-off within one process; hence one process per scope (README, "Uploads at the same time").
  The other terminal went through all 20 documents as copies, identification contention about 35 ms each, document
  wait up to 20.5 s; metric serialization reached 6.6 s on the largest documents with two processes sharing the
  machine. A second run of step 4 had a process finish all 20 while the processes took turns: identification
  contention 1,180, 268, 281 and 284 ms on four documents, the jittered wait at work. In that run, identification load
  reached 2,140, 1,531 and 2,115 ms on three documents (20-50 ms otherwise): observed, not explained (retries of the
  read, or Blob Storage under two processes).
- **Step 1**: passed. 03687424's 20 documents with `--parallel 20` in one process: all succeeded, no timeout,
  6,024 stems and 16,659 logs committed, as expected. 31.6 s in all, about 1.6 s a document (T057, before the token
  fix #222: 12-15 s a document). One scope, so the documents went one after the other: document wait grew from 0 to
  28.4 s for the last. A document's own work: metric serialization 0.75-3.1 s (the documents are cumulative, up to
  16,633 logs each), identification load 18-66 ms and save 34-154 ms as the manifest grew to 6,024 keys, metric
  uploads up to 223 ms, commit about 37 ms. The first document's contention, 2,192 ms, is the sign-in. The order was
  far from creation order (2026-01-24-0925 first, 2026-01-23-0537 third): with 20 started at once, each took the line
  when it reached its first stem. Since a Harvesting document holds every stem of its object so far, a later document
  taken first leaves earlier ones as copies; the counts are right either way, but each stem is stored from the first
  document uploaded, not the earliest. Exact hand-over order is a separate issue,
  [#230](https://github.com/ForestryAI/forestry-sdk-for-net/issues/230), agreed with the developer 2026-12-15.
