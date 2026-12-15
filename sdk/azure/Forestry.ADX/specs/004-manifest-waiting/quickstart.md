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
