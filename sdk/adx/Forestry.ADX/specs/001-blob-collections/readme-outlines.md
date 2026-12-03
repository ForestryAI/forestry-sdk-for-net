# README outlines (gate T058)

Code examples marked **[name]** are tested (T057) and shown word for word.

## Forestry.ADX

| Section | What it says |
|---|---|
| Opening | Uploads a document's telemetries to Azure Blob Storage, where Azure Data Explorer (ADX) reads them as external tables. Never talks to ADX itself |
| Quick start | **[client]** and **[upload]**: a Harvesting document, with the Forestry.ADX.StanForD package |
| Access | The identity needs a role that can write blobs, such as Storage Blob Data Contributor. Owner or Contributor is not enough: the upload fails with `403 AuthorizationPermissionMismatch` |
| How an upload works | Read, gather, send in blocks, commit. Picture of the steps, with one document as the example. Nothing is visible before the whole document was read; blocks of a failed one disappear after 7 days |
| Reading the blobs in ADX | Folder layout, and the external table declared over it (below) |
| Blob names | Each part of the name and why. Why a name is not safe against duplicates: telemetries repeated in a later document are stored again |
| Results and failures | **[results]**: stored, stored before, not stored; when an exception comes instead |
| Documents of your own | **[blob definition]** and **[upload options]**; the characters allowed in paths and names |
| Options | Block size, target size, retries; what each costs in memory |
| Planned | The manifest against duplicates, joining small blobs, Parquet, readable blobs |

## Forestry.ADX.StanForD

| Section | What it says |
|---|---|
| Opening | Uploads StanForD documents with Forestry.ADX in one call |
| Quick start | **[client]** and **[upload]** |
| What the preset sets | Table of every value: telemetries, folders, date, contract, blob name, sizes |
| Adjusting the preset | **[adjust]** |
| Machine names | `Skördare 7/B` becomes `Skordare-7-B` in the blob's name only |
| Later | Forwarding and Quality |

## The external table

The command is in Forestry.ADX's README, from Microsoft's documentation (2026-12-03). To check against a real cluster
(T062): the path format, that gzip blobs of several members are read, and that properties match columns by name.
