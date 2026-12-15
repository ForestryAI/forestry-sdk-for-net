# Data Model: Uploads of one scope wait in order

| Type | Package | Kind | Reason to exist (C0) | Java / Python counterpart (C4) |
|---|---|---|---|---|
| `ManifestQueue` | Forestry.ADX | internal, one per client | lines up a client's uploads per manifest name (R1) | a map of FIFO waiters (`CompletableFuture` / `asyncio.Future`) |
| `ManifestLeases` | Forestry.ADX | internal, changed | takes its turn before leasing; releases the turn after the lease; equal jitter (R2, R3) | unchanged |
| `UploadTimings` | Forestry.ADX | public, sealed, new | the time an upload spent per phase (R5) | a record of `Duration` / `timedelta` |
| `UploadResult.Timings` | Forestry.ADX | public property, new | gives the timings with the result | a field |
| `AzureDataExplorerClientOptions.Random` | Forestry.ADX | internal, new | replaceable random source for jitter, beside `TimeProvider` | an injected `Random` / `random.Random` |
| `DocumentScope` | samples/stanford | sample | a document's scope (first `ContractNumber`, `MachineUserID` else `MachineKey`) and creation time (R6, R7) | n/a |
| `TransferTimes` | samples/stanford/transfers | sample | measures and prints the tables (R6) | n/a |

## ManifestQueue

- **State per name**: the holder (an upload) or none, and the waiters in order.
- **Ask** (name, deadline, cancellation): the holder when the name is free, else a waiter at the end of the line.
- **Hand over** (name): the next waiter still waiting becomes the holder; a name with no holder and no waiter is
  removed.
- **Leave** (timeout or cancellation): the waiter is removed; a turn it was just given passes on.

## UploadTimings

| Member | Type | Rule |
|---|---|---|
| `DocumentWait` | `TimeSpan` | zero without an identification; summed over the document's scopes |
| `IdentificationContention` | `TimeSpan` | zero without an identification; summed over the document's scopes |
| `IdentificationLoad` | `TimeSpan` | zero without an identification |
| `MetricSerialization` | `TimeSpan` | the reading loop (deserializing the document, writing metrics), less the phases above and `MetricUploads` |
| `MetricUploads` | `TimeSpan` | sum over blocks |
| `MetricCommit` | `TimeSpan` | |
| `IdentificationSave` | `TimeSpan` | zero when nothing is saved |
| `IdentificationRelease` | `TimeSpan` | zero without an identification |
| `Total` | `TimeSpan` | the sum of the others |
