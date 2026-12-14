# Release History

## 1.0.0-beta.1 (Unreleased)

### Features Added
- `AzureDataExplorerClient` uploads a document's telemetries to Azure Blob Storage as gzip JSON Lines blobs, laid out
  by a `BlobDefinition`. Blobs are committed only once the whole document was read.
- `UploadOptions.CreateIdentification` leaves out telemetries stored before (ADX spec 003, #191). A
  `TelemetryIdentification` gives each telemetry a scope, a key and an optional fingerprint; the upload keeps a JSON
  manifest per scope, `manifest/{identification}/{scope}.json`, leased while it runs (15 s, renewed every 10 s), and
  saves it only after every blob was committed, so a failure can store a telemetry twice, never lose one.
- `UploadResult.Copies` counts what was left out as stored before, beside `Ignored`, and `UploadResult.Manifests` lists
  each manifest with the keys added and whether it was saved.
- `UploadOptions.InvalidIdentity` (default `Fail`) and `UploadOptions.FingerprintMismatch` (default `Set`) react with
  `IdentityReaction` `Fail`, `Ignore` or `Set`. A fingerprint mismatch, a likely wipe of a machine's computer, writes
  the event `FingerprintMismatch` on the event source `Forestry-ADX` and increments its counter `fingerprint-mismatch`.
- `UploadOptions.MaxManifestWait` (30 s) bounds waiting for a manifest another upload holds; `MaxManifestSize` (16 MiB)
  bounds the manifest read.

### Breaking Changes
- `UploadResult.LeftOut` renamed `Ignored`; it counts the telemetries without a partition, and those an
  `IdentityReaction.Ignore` left out too.
