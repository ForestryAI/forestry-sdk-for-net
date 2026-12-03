# Forestry ADX StanForD

The bridge between [Forestry.ADX](../Forestry.ADX/README.md) and
[Forestry.StanForD](../../stanford/Forestry.StanForD/README.md): presets that upload StanForD documents to
Azure Blob Storage for Azure Data Explorer in one call. It is being built; this README states the goals.

## Goals

- **Harvesting in one call**: `UploadHarvestingAsync` on the client uploads one Harvesting document, as stems
  and logs, from a `Stream` or a `PipeReader`.
- **Presets, adjustable**: the partitions, blob names and sizes come set; `AddHarvesting()` on the client's
  options adjusts them.
- **Later**: Forwarding and Quality, once Forestry.StanForD reads them.

## Status

`UploadHarvestingAsync` and `AddHarvesting` work. The work is
[ADX spec 001](../Forestry.ADX/specs/001-blob-collections/spec.md).
