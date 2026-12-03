# Forestry ADX

The [Azure Data Explorer](https://learn.microsoft.com/en-us/azure/data-explorer/data-explorer-overview)
client of the Forestry SDK, and the first client to observe a deserialization. It is being built;
this README states the goals. The SDK's [README](../../../README.md#big-data-clients) explains the whole
path, from a device document to telemetries that feed a client's pipeline and on to big data.

## Named after the platform, not the storage

Telemetries land in Azure Blob Storage, but ADX is where they are analysed. What this client knows
is ADX's analysis design: which collections exist, how they are partitioned, and how files are laid
out so ADX can read them. Blob Storage is where the files go, not what shapes them, so the client is
named after ADX.

## Goals

- **Observing a deserialization.** The client registers an observer factory in `DeserializeOptions`
  ([Observing a deserialization](../../serialization/Forestry.Serialization/README.md#observing-a-deserialization)),
  one observer per deserialization.
- **Collections and partitions.** The observer gathers telemetries into collections: one telemetry
  type and one partition per collection, as ADX's analysis design expects. Partition folders and file
  names belong here (#147).
- **Writing and sealing.** Collections are written as JSON Lines during the POC, Parquet later, and
  sealed when they reach their size or their document has been read completely.
- **Sending.** Sealed collections go to Azure Blob Storage through a client pipeline with
  [Forestry.Core](../../core/Forestry.Core/README.md)'s defaults.

## Open

- How ADX reads the files: external tables over blob storage, or ingestion from blob storage.
- Whether the Blob Storage writer becomes a package of its own (e.g. `Forestry.ADX.Blob`), so the
  collection and partition design can be tested without Azure.

## Status

`AzureDataExplorerClient` uploads a document, and
[Forestry.ADX.StanForD](../Forestry.ADX.StanForD/README.md) uploads a Harvesting document in one call. See
[where the POC stands](../../../README.md#where-the-poc-stands).
