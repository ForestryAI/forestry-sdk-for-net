# Terms

One word for one thing. These are the words this repository uses, in code and in text, and what each of them means. When
two words seem to mean the same, one of them belongs under [Words we replaced](#words-we-replaced).

Each package's constitution, `.specify/memory/constitution.md` in the package's folder, defines the words that only that
package needs.

The code does not follow all of these yet: [Not changed yet](#not-changed-yet) lists where it differs.

## What is measured

| Term | Meaning | Example |
|---|---|---|
| **Telemetry** | Information a forestry device emits, as one flat record when deserializing. Many are *telemetries* | A stem, a log, a machine |
| **Metric** | A written record. Its information comes primarily from one telemetry, but also from related ones, flattened into the same record | A stem, together with the machine that felled it |
| **Key** | A running number the machine creates. StanForD's term, and it may change: see below | A stem key |

**Key may change.** The word comes from StanForD, and so far only production is covered. Transport and measuring are
still to come, and may identify things in another way or use the word differently. Do not build on it as a general term.

## Telling metrics apart

The same stem can come in more than one document, and should be written once. To know that it is the same stem, some of
its members must identify it.

| Term | Meaning | Example |
|---|---|---|
| **Interpretation** | Somebody's view of which members identify a metric. It varies: StanForD, papiNet and Forestry AI each have one, and you can have your own | For a stem, StanForD: machine key and stem key. papiNet: machine key, object key and stem key. Forestry AI: contract number, machine user id and stem key |
| **Identification** | What identifies one metric: the values of the members the interpretation chose | One stem's machine key, object key and stem key |
| **Duplicate** | A metric whose identification has been written already | A stem that a later document repeats |
| **Manifest** | A file listing the identifications already written, so that duplicates can be left out | |

Every metric has the members that identify it. Which members those are depends on the interpretation.

An interpretation is used only when writing to a resource's storage. Forestry AI's is the default, since it handles known
problems with the other two: machine keys that nothing registers, and machines that start their keys again.

The manifest is our own file. It is not part of Azure Data Explorer (ADX), which never reads it. Apache Iceberg uses the
same word for something else: a list of data files.

## Writing

| Term | Meaning | Example |
|---|---|---|
| **Write** | The operation: putting metrics into storage | |
| **Resource** | What a client writes to | Azure Data Explorer, ClickHouse, a local folder |
| **Storage** | Where in the resource the files end up | A container in Azure Blob Storage, a directory |
| **Resource options** | What is written and what it looks like. They hold the storage options | Telemetries, interpretation, folder layout, format, file size |
| **Storage options** | Where the files go and how to get there | A folder's path; a container's address, sign-in and retries |

A local folder is the simplest resource: it is nothing more than its storage.

*Ingest* is not another word for write. Ingesting loads data into a database's own tables, which this repository does
not do: the files are read where they are.

## Words we replaced

| Not | But | Why |
|---|---|---|
| Row | Telemetry | It mixed up our records with rows and columns in a file format |
| Copy | Duplicate | It sounds like an operation. The operation is writing |
| Upload, for the operation | Write | It does not fit a local folder |
| Upload, for options | Resource, or storage for where the files go | The options do not describe the operation |
| Key, for what a manifest lists | Identification | A key is StanForD's running number, and one key is rarely enough to identify a metric |

## Not changed yet

| In the code today | Differs because |
|---|---|
| `UploadOptions` | They are resource options, except the block size, which is a storage option |
| `AzureDataExplorerClientOptions` holds the HTTP settings, such as retries | They are storage options, for Blob Storage |
| `UploadAsync`, `UploadResult` and other names with `Upload` | The operation is writing |
| `UploadResult.Copies` | They are duplicates |
| `HarvestingIdentification` and `ForwardingIdentification` | Each of their values, such as `PapiNet`, is an interpretation |
| `Key` and `Scope` in `TelemetryIdentity` | Together they are the identification |
| `MetricIdentification`, which chooses an interpretation when reading | An interpretation is used only when writing |
| `Id` on every metric | It only repeats the members that identify the metric, and will be removed |
