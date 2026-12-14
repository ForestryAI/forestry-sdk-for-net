# Release History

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
