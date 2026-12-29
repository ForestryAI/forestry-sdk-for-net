# Data model: which members identify a metric

No member is added or changed. `Id` leaves all four metrics.

## Members per interpretation

| Metric | StanForD | papiNet | Forestry AI | Forestry AI's fingerprint |
|---|---|---|---|---|
| `Stem` | `MachineKey`, `StemKey` | `MachineKey`, `ObjectKey`, `StemKey` | `OperationalContractNumber`, `MachineUserID`, `StemKey` | `StemNumber`, `DBH`, `ButtLogLength` |
| `Log` | the stem's, and `LogKey` | the stem's, and `LogKey` | the stem's, and `LogKey` | `StemNumber`, `DBH`; the butt log's `MachineLength` is its stem's `ButtLogLength` |
| `PartialLoad` | `MachineKey`, `LoadKey`, `PartialLoadKey` | none | `OperationalContractNumber`, `MachineUserID`, `LoadKey`, `PartialLoadKey` | `ObjectKey`, `LocationKey`, `DeliveryKey`, `UnloadingTime` |
| `ObjectEnd` | `MachineKey`, `ObjectKey` | none | `OperationalContractNumber`, `MachineUserID`, `ObjectKey`, `EndDate` | none: another end date is another end |

**When uploading, a log follows its stem**: it is stored or left out with it, so `LogKey` is not in the manifest. This
is unchanged.

## What a missing value does

All as today:

| Missing | While reading | While writing |
|---|---|---|
| `MachineKey` | The document fails | Never reached |
| `MachineUserID` | The document fails. Forwarding has a setting to accept it (`MachineUserIDMissing`) | Forestry AI's interpretation fails the upload by default (`InvalidIdentity`) |
| `OperationalContractNumber` | Warns by default, and stays empty | Fails the upload, whichever interpretation: the folders need it |

## `Metric`

An abstract class extending `Telemetry`, without members. It marks what is written, as opposed to context-only
telemetries.

## Stored files

`Stems`, `Logs`, `PartialLoads` and `ObjectEnds` lose the column `Id:string`. Folders, file names and manifests do not
change.
