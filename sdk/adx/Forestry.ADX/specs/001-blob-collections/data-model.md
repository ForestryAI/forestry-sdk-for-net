# Data Model: Collections of telemetries to Blob Storage for ADX

Public types of Forestry.ADX and Forestry.ADX.StanForD, with what each builds on (C0) and its counterparts
(C4): Java on `io.clientcore:core`, Python on `corehttp`, both in beta; names are checked when a port
starts.

## AzureDataExplorerClient

- **Builds on**: Forestry.Core's `ForestryClientPipeline.Create`, System.ClientModel's `BearerTokenPolicy`,
  Forestry.Serialization's `DeserializeAsync` and observer factories.
- **Holds**: the container URI (no SAS in this spec), the pipeline, the options.
- **Does**: `UploadAsync(Stream | PipeReader, UploadOptions, CancellationToken)` → `ClientResult<Upload>`.
- **Rules**: one document per call; no file paths; throws on a failure while reading, nothing committed;
  commit failures are outcomes, not exceptions (R11).
- **Counterparts**: Java: a client class over an `HttpPipeline` with a bearer token policy; Python: a
  client over a `PipelineClient` with `BearerTokenCredentialPolicy`.

## AzureDataExplorerClientOptions : ClientPipelineOptions

- **Builds on**: System.ClientModel's `ClientPipelineOptions` (retry, transport, network timeout, policies).
- **Adds**: `Uploads`, upload options by name (e.g. `Harvesting`), added by bridges' presets.
- **Counterparts**: Java: `HttpPipelineBuilder` settings plus a map of upload options; Python: keyword options.

## UploadOptions

- **Fields**: `DeserializeOptions` (the format's, e.g. `DeserializeXmlOptions`), `SerializeOptions`
  (`SerializeJsonLinesOptions`), `CreateLayout` (`Func<BlobLayout>`, called once per upload), `BlockSize`
  (4 MiB), `TargetSize` (100 MiB).
- **Rules**: the first upload with these options adds the client's observer factory to its deserialize options and
  locks them; sizes are uncompressed bytes; `BlockSize` ≤ `TargetSize`.
- **Counterparts**: a plain settings object in both.

## BlobLayout (abstract)

- **Builds on**: nothing; the extension point bridges implement (R8).
- **Does**: `GetPartition(Telemetry)` → `BlobPartition?`, for every telemetry; null leaves it out.
- **Rules**: a new instance per upload, so it may cache for one document; returning the same instance for
  the same partition is what keeps the client's work per telemetry to a reference comparison.
- **Counterparts**: Java: an abstract class or interface with a default method; Python: an abstract base
  class.

## BlobPartition (abstract)

- **Does**: `Path` (read once per partition), `GetBlobName(Telemetry first)` (once per collection),
  `GetSequence(Telemetry)` (every telemetry).
- **Rules**: paths and names only `a-z`, `A-Z`, `0-9`, `=`, `/`, `-`, `.`, checked by the client; the client
  adds `.jsonl.gz`; the full blob name is `{Path}/{name}.jsonl.gz`.
- **Counterparts**: as BlobLayout.

## Upload, UploadedCollection, UploadOutcome

- **Upload**: `Collections` (in the order they were opened); `LeftOut` (telemetries without a partition,
  per type).
- **UploadedCollection**: `BlobName`, `TelemetryType`, `First`, `Last`, `Count`, `Outcome`, and for
  `NotCommitted` the `Status` and `ErrorCode` of the refusing call.
- **UploadOutcome**: `Committed`, `AlreadyUploaded`, `NotCommitted`.
- **Counterparts**: records in both.

## Internal: BlobCollectionObserver, BlobCollection

- **BlobCollectionObserver : IAsyncObserver&lt;Telemetry&gt;**: one per upload; the upload's layout; open
  collections by partition instance (the last one checked first); closed collections waiting for the
  commit; the upload's `Guid` (R4, R6).
- **BlobCollection**: blob name, a `BoundedTelemetryStream` over a reusable buffer, block IDs put, first,
  last, count. States: **open** → (target size or document end) **closed** → (commit) **committed**,
  **already uploaded** or **not committed**; or (any error while reading) **abandoned**.

## Forestry.ADX.StanForD

- **AddHarvesting(this AzureDataExplorerClientOptions, Action&lt;UploadOptions&gt;? configure)**: adds or
  adjusts the upload options named `Harvesting`.
- **UploadHarvestingAsync(this AzureDataExplorerClient, Stream | PipeReader, CancellationToken)**: uploads
  with the client options' `Harvesting` upload options, or the default preset.
- **Harvesting preset**: `DeserializeXmlOptions().AddHarvesting()`, `SerializeJsonLinesOptions().AddHarvesting()`,
  `() => new HarvestingLayout()`.
- **HarvestingLayout : BlobLayout**: Stem → `stem`, Log → `log`, anything else left out; partitions cached
  per type by contract (the previous telemetry's checked first); path
  `{folder}/year={yyyy}/month={MM}/day={dd}/contract={OperationalContractNumber}` from
  `HarvestingCreationTime` (UTC, the header's, same for the whole document), interpolated once per contract;
  name `{MachineUserID}-{StemKey}`; sequence `StemKey` (R9).
- **Counterparts**: extension functions (Kotlin) or static helpers (Java); module functions (Python).
