# Data model: Forestry.StanForD.Harvesting, identified by StanForD's keys

Members added, removed or moved by spec 003. Members not listed are unchanged (spec 001's data model). Sources are
StanForD V4p1 element paths.

## Forestry.StanForD (stays)

### `Metric` (new, abstract, extends `Telemetry`; R26)

| Member | Type | Source | Rule |
|---|---|---|---|
| `Id` | `string`, `required` | constructed by the metric's message package with `Identification.Create` | never empty once enumerated (FR-016) |

### `Machine` (context-only; extends `Telemetry`)

| Member | Type | Source | Change |
|---|---|---|---|
| `MachineKey` | `string` | `Machine/MachineKey` | **new**; as written; required (FR-006); GUID checked per `PolicyReaction` (R28) |
| `MachineOwnerID` | `string` | `Machine/MachineOwnerID` | **new**; as written; empty when missing, nothing fails |
| `MachineUserID` | `string` | `Machine/MachineUserID` | unchanged; required as today, form unchecked (FR-020) |
| `LoggingContractorBusinessID` | `string` | `Machine/LoggingContractor/BusinessID` | unchanged |

### Common definitions (context-only)

| Type | Change |
|---|---|
| `ObjectDefinition`, `SpeciesGroupDefinition`, `ProductDefinition`, `OperatorDefinition` | `Id` **removed** (FR-003, R27); keys and other members unchanged |
| `ObjectDefinition.ContractNumber` | stays a `string`; empty allowed; checked per `PolicyReaction` (R29) |

### `Identification` (static, rewritten; R25)

`Create(machineReference, params ReadOnlySpan<int> keys)` → `"{machineReference}_{key1}_{key2}…"`; `Delimiter = '_'`.
Keys are `int`, as the key members; StanForD's `KeyType` is `unsignedLong`, and why `int` suffices is documented (R25).
The machine reference is `MachineKey` for StanForD's `Id` (Harvesting) and papiNet's interpretation, `MachineUserID`
for Forestry AI's.

### Options and settings (R31)

| Type | Member | Default |
|---|---|---|
| `PolicyReaction` (enum) | `Fail`, `Warn`, `Ignore` | |
| `StanForDOptions` | `MachineKeyNotGuid` | `Fail` (StanForD's rule) |
| `StanForDOptions` | `ContractNumberMissing` | `Warn` |

## Forestry.StanForD.Harvesting (moved; namespace `Forestry.StanForD.Harvesting`, R23)

### `Stem` : `Metric`

| Member | Type | Source | Change |
|---|---|---|---|
| `Id` | `string` (inherited) | `Identification.Create(MachineKey, StemKey)` | **was** `{contract}-{machine user id}-{stem key}` |
| `MachineKey` | `string` | `Machine/MachineKey` | **new** dimension (FR-001) |
| `MachineOwnerID` | `string` | `Machine/MachineOwnerID` | **new** dimension (FR-001) |
| `OperationalContractNumber` | `string` | `ObjectDefinition/ContractNumber` of the stem's object | may now be empty (FR-022) |
| `AttachmentCenterLatitude`, `AttachmentCenterLongitude`, `AttachmentCenterAltitude` | `decimal` | `StemCoordinates/Latitude`, `Longitude`, `Altitude` with `receiverPosition` "Attachment center" (V4) or "Crane tip position when felling the tree" (version 3) | **new** dimensions (FR-025, R37); signed by category as `BaseMachine*` |
| `MachineUserID`, `ObjectKey`, `StemKey`, `StemNumber`, `DBH`, `SpeciesGroupKey`, `HarvestingCreationTime`, … | | | unchanged |

### `Log` : `Metric`

| Member | Type | Source | Change |
|---|---|---|---|
| `Id` | `string` (inherited) | `Identification.Create(MachineKey, StemKey, LogKey)` | **was** `{contract}-{machine user id}-{stem key}-{log key}` |
| `MachineKey`, `MachineOwnerID` | `string` | the machine around the log | **new** dimensions |
| `OperationalContractNumber` | `string` | the stem's object | may now be empty |
| `StemKey`, `LogKey`, `MachineUserID`, `StemNumber`, lengths and diameters, … | | | unchanged |

### `HarvestingOptions`

| Member | Type | Default |
|---|---|---|
| `Unmatched` | `UnmatchedOccurrence` | `Fail` (unchanged) |
| `MachineKeyNotGuid` | `PolicyReaction` | `Ignore` (FR-018) |
| `ContractNumberMissing` | `PolicyReaction` | `Warn` (FR-022) |

## Interpretations from members alone (US3, SC-003)

| Interpretation | Stem | Log |
|---|---|---|
| StanForD | `Id` (= `MachineKey`, `StemKey`) | `Id` (+ `LogKey`) |
| papiNet use case 05 | keys only: `MachineKey` + `ObjectKey` + `StemKey` (developer, 2026-12-10; the creation time identifies the document, never a stem) | + `LogKey` |
| Forestry AI | `OperationalContractNumber` + `MachineUserID` + `StemKey`, checked by `StemNumber`, `DBH`, `SpeciesGroupKey` | + `LogKey`, checked by `StemNumber`, `MachineLength`, butt and top diameter over bark |

## Policy reactions

| Situation | `Fail` | `Warn` | `Ignore` |
|---|---|---|---|
| Machine key not a GUID (once per machine and document) | `InvalidDataException`, naming the machine | event `MachineKeyNotGuid`; key used as written | key used as written |
| Object without a contract number (once per object and document) | `InvalidDataException`, naming the object key | event `ContractNumberMissing`; contract empty | contract empty |
| Machine key missing or empty | always `InvalidDataException`, naming the stem or log (FR-006) | | |
