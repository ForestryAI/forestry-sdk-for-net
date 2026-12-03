# Release History

## 1.0.0-beta.1 (Unreleased)

### Features Added
- `AzureDataExplorerClient` uploads a document's telemetries to Azure Blob Storage as gzip JSON Lines blobs, laid out
  by a `BlobDefinition`. Blobs are committed only once the whole document was read.
