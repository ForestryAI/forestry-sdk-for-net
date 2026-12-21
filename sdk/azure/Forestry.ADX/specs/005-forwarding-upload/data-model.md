# Data model: Upload Forwarding documents

No new telemetry: `PartialLoad` and `ObjectEnd` are Forestry.StanForD.Forwarding's.

## Public types (Forestry.ADX.StanForD)

| Type | Why it exists | Builds on (C0) | Java / Python (C4) |
|---|---|---|---|
| `ForwardingUpload` | One call to upload, one to adjust the preset | `AzureDataExplorerClient`, `UploadOptions` | static methods / functions taking the client, as for Harvesting |
| `ForwardingBlobDefinition` | Folder and name of each blob | `BlobDefinition` | a subclass |
| `ForwardingIdentification` | One choice for the `Id` and for what is a copy | `MetricIdentification` (Forwarding), `TelemetryIdentification` | a class with constants |

Internal, moved out of `HarvestingBlobDefinition` (R2): `ContractPartitions`, `MachineName`.

## Identities

| Identification | Telemetry | `Id` | Scope (one manifest) | Key | Fingerprint |
|---|---|---|---|---|---|
| Forestry AI | `PartialLoad` | `{MachineUserID}_{contract}_{LoadKey}_{PartialLoadKey}` | contract, `MachineUserID` | `{LoadKey}_{PartialLoadKey}` | `{ObjectKey}:{LocationKey}:{DeliveryKey}:{UnloadingTime}` |
| Forestry AI | `ObjectEnd` | `{MachineUserID}_{contract}_{ObjectKey}` | the same | `end_{ObjectKey}_{EndDate}` | none |
| StanForD | `PartialLoad` | `{MachineKey}_{LoadKey}_{PartialLoadKey}` | `MachineKey` | `{LoadKey}_{PartialLoadKey}` | none |
| StanForD | `ObjectEnd` | `{MachineKey}_{ObjectKey}` | the same | `end_{ObjectKey}` | none |

- A telemetry missing a value its scope needs has no identity, and `UploadOptions.InvalidIdentity` decides (fail by
  default).
- Two object ends with different end dates have the same `Id` under Forestry AI's: the `Id` names the object, and
  `UniqueObjectEnds()` keeps the latest.

## Layout

| Telemetry | Folder | Blob name |
|---|---|---|
| `PartialLoad` | `partial-load/year=…/month=…/day=…/contract=…/` | `{machine user id}-{document's creation time}-{first load key}.jsonl.gz` |
| `ObjectEnd` | `object-end/year=…/month=…/day=…/contract=…/` | `{machine user id}-{document's creation time}-{first object key}.jsonl.gz` |
| Manifests | `manifest/{identification}/` | `{scope}.json` |
