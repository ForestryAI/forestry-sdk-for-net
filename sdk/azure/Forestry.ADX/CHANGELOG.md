# Release History

## 1.0.0-rc.3 (2026-12-15)

### Features Added
- **`UploadResult.Timings`**: the time an upload spent per phase, as `UploadTimings` (`DocumentWait`,
  `IdentificationContention`, `IdentificationLoad`, `MetricSerialization`, `MetricUploads`, `MetricCommit`,
  `IdentificationSave`, `IdentificationRelease`), adding up to `Total`. The README's "Where an upload's time goes" says
  what each points to.

### Bugs Fixed
- Uploads of one scope at the same time could time out: a waiting upload retried while the holder uploaded documents
  back to back, and could miss every release (#219). Uploads of one client now wait for a manifest in a line, first come,
  first served, and only the upload whose turn it is calls Blob Storage. The line has no deadline; only cancellation ends
  that wait. An upload already holding another manifest waits in it up to `MaxManifestWait`, so two uploads taking
  scopes in opposite orders cannot wait for each other forever.
- An upload never waited for a manifest another process held: creating the manifest when missing answers
  `412 LeaseIdMissing` when another holds its lease, which was taken for a refusal. It now means the manifest exists,
  and the upload waits for the lease.

### Behavior Changes
- `MaxManifestWait` counts only the wait for a lease another process holds, from the upload's turn; its
  `TimeoutException` says another process held the manifest.
- Waiting for another process's lease, an upload tries again after a pause doubling from 250 ms to 2 s, each wait drawn
  at random between half the pause and the pause, so waiting processes do not try together.
- The README explains uploading many documents from one client (a bounded `Parallel.ForEachAsync`, one upload per
  document), and that several processes are safe only when each owns whole scopes.

## 1.0.0-rc.2 (2026-12-14)

### Bugs Fixed
- Every request asked the credential for a token, about a second each with the Azure CLI's credential: an upload with an
  identification spent about 10 s a document signing in. The client now reuses its token until shortly before it
  expires, through Forestry.Core 1.0.0-rc.2's `ForestryBearerTokenPolicy` (#222).

## 1.0.0-rc.1 (2026-12-14)

The first release, on nuget.org.

### Features Added
- **`AzureDataExplorerClient`** uploads one document's telemetries to Azure Blob Storage as gzip JSON Lines blobs, for
  Azure Data Explorer external tables, laid out by a `BlobDefinition` and its partitions. Blobs are committed only once
  the whole document was read; built on Forestry.Core's pipeline.
- **Leaving out copies**: `UploadOptions.CreateIdentification` gives each telemetry a scope, a key and an optional
  fingerprint. The upload keeps a JSON manifest per scope, `manifest/{identification}/{scope}.json`, leased while it
  runs, and saves it after every blob was committed: a failure can store a telemetry twice, never lose one.
- **Reactions**: `InvalidIdentity` and `FingerprintMismatch` take `IdentityReaction` `Fail`, `Ignore` or `Set`; a
  fingerprint mismatch writes the event `FingerprintMismatch` on the event source `Forestry-ADX`.
- **Results**: `UploadResult` lists the blobs, counts `Copies` and `Ignored`, and lists each manifest with the keys
  added and whether it was saved.
- **Limits**: `MaxManifestWait` (30 s) and `MaxManifestSize` (16 MiB).

### Known Issues
- Two uploads of one scope at once: one can time out waiting for the manifest while the other uploads documents
  back to back (#219). Nothing is lost or duplicated.
