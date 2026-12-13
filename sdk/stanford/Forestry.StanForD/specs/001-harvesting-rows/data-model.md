# Data Model: Harvesting rows

Spec: [spec.md](spec.md) · Research: [research.md](research.md)

All members are single values (C0). Names follow the StanForD element names where one exists.
Members marked *(US7)* wait on the query groups (US6) and carry a trace to their use (C3).

## Enumerated rows

Drafted in `src/` during US5 (2026-11-13, [findings-us5.md](findings-us5.md)); the code is the
source of each member's StanForD origin (its doc comment). Each row has three regions:
**identification**, **metrics** and **dimensions** (partitioning was a region until StanForD spec 002,
#155: how a store partitions is the store's choice). Members copied from a common
definition sit next to the key that refers to it. Set by: *name* = read directly by element name;
*policy* = set by an identification, document or conditional-mapping policy (none written yet).

### Stem (`src/Metrics/Stem.cs`)

| Region | Members | Set by |
|---|---|---|
| identification | `Id` (`string`, `{MachineKey}_{StemKey}` by default, inherited from `Metric` since StanForD spec 003; built last from the configured `MetricIdentification`, ADX spec 003 R15), `MachineKey` (`string`), `StemKey` (`int`): StanForD's identification, nothing else (regrouped 2026-12-13) | `StemKey` name; others policy |
| metrics | `ProcessingCategory`, `BaseMachineLatitude`, `BaseMachineLongitude` (signed `decimal` degrees, the base machine's position only), `BaseMachineAltitude`, `CoordinateReferenceSystem`, `BoomAngleFelling`, `BoomAngleLastLogCut`, `BoomExtensionFelling`, `BoomExtensionLastLogCut` (`int`; 65535 is the schema's default value), `DBH` (`int`), `ButtLogLength` (`int`, the first log's `MachineLength`, 0 without logs; set when that log completes, ADX spec 003 R3), `AttachmentCenterLatitude`, `AttachmentCenterLongitude`, `AttachmentCenterAltitude` (signed `decimal`, the crane tip's position when felling, StanForD spec 003 FR-025) | policy (US8): from the `StemCoordinates`, `Latitude`, `Longitude`, `BoomPositioning` and `SingleTreeProcessedStem` rows; `ProcessingCategory` by name |
| dimensions | `OperationalContractNumber`, `MachineUserID`, `MachineOwnerID` (`string`; in the identification region until 2026-12-13: other interpretations build their `Id` from them), `ObjectKey`, `ObjectName`, `SpeciesGroupKey`, `SpeciesGroupName`, `OperatorKey`, `OperatorBusinessName` | keys by name; names by policy from the definitions |

### Log (`src/Metrics/Log.cs`)

| Region | Members | Set by |
|---|---|---|
| identification | `Id` (`string`, `{MachineKey}_{StemKey}_{LogKey}` by default, inherited from `Metric` since StanForD spec 003; built last from the configured `MetricIdentification`, ADX spec 003 R15), `MachineKey` (`string`), `StemKey`, `LogKey` (`int`): StanForD's identification, nothing else (regrouped 2026-12-13) | `LogKey` name; others policy |
| metrics | `MachineVolumeOverBark`, `MachineVolumeUnderBark`, `MachineVolumePrice` (`decimal`); their estimates `MachineVolumeOverBarkEstimated`, `MachineVolumeUnderBarkEstimated`, `MachineVolumePriceEstimated` (`decimal`, StanForD "m3sobEstimated", "m3subEstimated", "m3 (price) Estimated"; a log has measured or estimated volumes, #155); `MachineLength` and the eight diameters `MachineDiameterButtOverBark`, `MachineDiameterButtUnderBark`, `MachineDiameterMidOverBark`, `MachineDiameterMidUnderBark`, `MachineDiameterMidHKSOverBark`, `MachineDiameterMidHKSUnderBark`, `MachineDiameterTopOverBark`, `MachineDiameterTopUnderBark` (`int`, 0 when not measured) | conditional mapping |
| dimensions | `OperationalContractNumber`, `MachineUserID`, `MachineOwnerID` (`string`; in the identification region until 2026-12-13); `DiameterUnit`, `LengthUnit`, `VolumeUnit` (root attributes, not converted); the stem's dimensions (see "Dimensions (US7)"); `ProductKey`, `ProductName`, `ProductInfo`, `ProductUserID`, `ProductVersion`, `ProductDestinationBusinessName`, `ProductDestinationBusinessID`; `CuttingReason`; `TopSawing`; `FindButtEndFunction` | `ProductKey`, `TopSawing`, `FindButtEndFunction` by name; others policy |

### Document and contract sources (US3, FR-006, FR-007, FR-009)

| Member (Stem and Log) | Source | Set when |
|---|---|---|
| `HarvestingCreationTime` | `HarvestedProductionHeader/CreationDate`, converted to UTC (the document keeps the machine's offset) | the row completes; no creation date fails |
| `OperationalContractNumber` | `ObjectDefinition/ContractNumber` of the object the stem's `ObjectKey` refers to (a log through its stem) | the row completes; a stem with no `ObjectKey` fails |
| `ObjectName` (a dimension) | `ObjectDefinition/ObjectName`, same object | the row completes |

`HarvestedProductionHeader` is a row type that never comes out, kept until the document ends.

### Dimensions (US7, built 2026-11-14; FR-021 to FR-023)

Copied onto every row they apply to, a stem's onto its logs too, so queries need no joins. ✓ = a
member that exists today (some still empty until US7 sets them).

| Group | Members | Rows | From StanForD |
|---|---|---|---|
| Stem | `StemNumber` (a sequence per object; its highest value against the stems counted shows a missing document) | Stem, Log | `Stem/StemNumber` |
| Stem | `DBH` (copied onto each log as it completes; StanForD writes it before the logs, ADX spec 003 R2) | Log | `SingleTreeProcessedStem/DBH` |
| Object | `ObjectKey` ✓ (Stem), `ObjectName` ✓, `ObjectUserID` | Stem, Log | `ObjectDefinition` |
| Sub-object | `SubObjectKey`, `SubObjectName`, `SubObjectUserID` | Stem, Log | `Stem/SubObjectKey`, `ObjectDefinition/SubObject`; a sub-object the document does not define leaves the name and user id empty, the key kept (StanForD spec 002, #155) |
| Species group | `SpeciesGroupKey` ✓ (Stem), `SpeciesGroupName` ✓, `SpeciesGroupInfo`, `SpeciesGroupUserID`, `SpeciesGroupVersion` | Stem, Log | `SpeciesGroupDefinition` |
| Operator | `OperatorKey` ✓ (Stem), `OperatorBusinessName` ✓, `OperatorUserID` | Stem, Log | `OperatorDefinition` (business name from `ContactInformation`) |
| Machine | `MachineUserID`, `LoggingContractorBusinessID`, `MachineKey`, `MachineOwnerID` (StanForD spec 003) | Stem, Log | `Machine/MachineUserID`, `Machine/LoggingContractor/BusinessID`, `Machine/MachineKey`, `Machine/MachineOwnerID` |
| Product | `ProductKey` ✓, `ProductName` ✓, `ProductInfo` ✓, `ProductUserID`, `ProductVersion` ✓ | Log | `ClassifiedProductDefinition` |
| Destination | `ProductDestinationBusinessName`, `ProductDestinationBusinessID` | Log | `ClassifiedProductDefinition/ProductDestination` |

User Ids are StanForD's external references, the keys a papiNet add-on would join on; their
`agency` attribute is left out for now. Stem metrics in wrapper elements (coordinates, altitude,
coordinate reference system, boom positions, DBH) are User Story 8 (built 2026-11-14).

### Common definitions (`src/Dimensions/`)

| Row | Identification | Members the rows copy |
|---|---|---|
| `Machine` | `MachineKey`, `MachineUserID`, `MachineOwnerID` (StanForD spec 003) | — |
| `ObjectDefinition` | `ObjectKey` (no `Id` since StanForD spec 003) | `ObjectName`, `ContractNumber` |
| `SpeciesGroupDefinition` | `SpeciesGroupKey` | `SpeciesGroupName` |
| `OperatorDefinition` | `OperatorKey` | `OperatorBusinessName` (from `ContactInformation`, by policy; never personal details) |
| `ProductDefinition` | `ProductKey` | `ProductName`, `ProductInfo`, `ProductVersion` (from `ClassifiedProductDefinition`, by policy) |

Traces to query groups (C3) are added at US7, after US6.

## Context rows (internal, never enumerated)

Read like any row, held in transient memory by their policies, never handed to the caller. Expect
the list to grow (research R2).

| Row | Members read | Used by |
|---|---|---|
| `HarvestedProduction` (root) | `DiameterUnit`, `LengthUnit`, `VolumeUnit` (attributes); `Version` only after the POC | unit dimensions on Log |
| `HarvestedProductionHeader` | `CreationDate` | `HarvestingCreationTime` (UTC), a dimension |
| `Machine` | `MachineKey`, `MachineUserID`, `MachineOwnerID` (StanForD spec 003; `MachineKey` was not read under spec 002) | Identification, dimensions |
| `ObjectDefinition` | `ObjectKey`, `ObjectName`, `ContractNumber` | Identification (defined keys, the contract) |
| `SpeciesGroupDefinition` | `SpeciesGroupKey`, `SpeciesGroupName` | Identification, dimensions |
| `ProductDefinition` | `ProductKey`; names via `ClassifiedProductDefinition` | Identification, dimensions |
| `OperatorDefinition` | `OperatorKey`; business name via `ContactInformation` (never personal details) | Identification, dimensions |
| `SingleTreeProcessedStem` | e.g. `DBH` | sets Stem members *(US7)* |
| `LogVolume` | `LogVolumeCategory`, `LogMeasurementCategory` (attributes), `Value` (content) | Conditional mapping onto the open Log |
| `LogMeasurement` | `LogMeasurementCategory` (attribute), its only member | held while its diameters are read; each closed `LogDiameter` updates a Log member |
| `LogDiameter` | `LogDiameterCategory` (attribute), `Value` (content) | Conditional mapping onto the open Log |

## Policy state (per enumeration, cleared at its end)

| State | Bounded by (C5) |
|---|---|
| Machine user id | one per document |
| Header creation date | one per document |
| Defined keys and their timestamps, per definition kind | number of definitions |
| Current stem key and its object start date | one stem |
| Open Stem and Log rows (captured at `Construct`) | one stem, one log |
| Open context rows (e.g. `LogMeasurement`) | the document's depth |

## Validation rules

- No machine user id held when a Stem completes: fail (FR-005, #155).
- A reference key not defined earlier: fail, naming the stem and the key.
- An occurrence matching no condition: fail by default, or ignore (FR-012).
- Two occurrences for the same conditional member in one row: fail (FR-013).
