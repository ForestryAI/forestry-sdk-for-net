# Data Model: Forwarding

Spec: [spec.md](spec.md) · Research: [research.md](research.md)

All members are single values (C0). "Serves" names the questions F1-F6 in the spec (C3). A `?` means the member is
`null` when the document says nothing (R42); a missing text is empty. Names that `Stem` and `Log` also have are the same
there, so one filter works on both.

Members are lifted from StanForD with their names (FR-012). Where the Swedish market gives a free text a meaning, the
doc comment says so in `<remarks>`, apart from what StanForD says in `<summary>`:

```csharp
/// <summary>
/// Free text about the delivery, from StanForD <c>DeliveryDefinition/DeliveryInfo</c>, as written
/// </summary>
/// <remarks>
/// In Sweden usually the assortment code, the tradable goods, such as <c>104-1</c> for birch pulpwood. That is
/// industry practice, not a rule in StanForD, so other texts occur. It is not the product, which is a cutting
/// instruction. See Skogforsk, Introduction to StanForD 2010, appendix 3
/// </remarks>
public string DeliveryInfo { get; set; } = string.Empty;
```

`RoadCondition` gets remarks in the same way: StanForD has no standard for it, and the Swedish road standard is probably
what it is meant to hold (U1).

## Metrics

### `PartialLoad`: one delivery at one landing, on one trip

StanForD identifies it by `MachineKey`, `LoadKey` and `PartialLoadKey`. Spec 005 removed `Id`, which joined them.

| Region | Member | Type | From StanForD | Serves |
|---|---|---|---|---|
| identification | `MachineKey` | `string` | `Machine/MachineKey` | F5 |
| | `LoadKey` | `long` | `Load/LoadKey` | F5 |
| | `PartialLoadKey` | `int` | `PartialLoad/PartialLoadKey` | copies |
| metrics | `VolumeUnderBark` | `decimal?` | `LoadVolume`, "Volume, m3sub" | F1, F2, F4, F5 |
| | `VolumeOverBark` | `decimal?` | `LoadVolume`, "Volume, m3sob" | F1, F2, F4 |
| | `BundleVolume` | `decimal?` | `LoadVolume`, "Solid volume of bundles (length*cross sectional area), m3" | F1, F2 |
| | `LooseVolume` | `decimal?` | `LoadVolume`, "Loose volume, m3" | F1, F2 |
| | `WholeTreeVolume` | `decimal?` | `LoadVolume`, "Solid volume including bark, branches and needles, m3" | F1, F2 |
| | `GreenMassLoading` | `decimal?` | `LoadGreenMass`, "Loading" | F1, F2 |
| | `GreenMassUnloading` | `decimal?` | `LoadGreenMass`, "Unloading" | F1, F2 |
| | `EstimatedNumberOfLogs` | `int?` | `LoadNumberOfItems`, "Estimated number of logs" | F1 |
| | `NumberOfBundles` | `int?` | `LoadNumberOfItems`, "Number of bundles" | F1 |
| | `DistanceFromLastUnloading` | `int?` | `Load/DistanceFromLastUnloading`, metres. **The trip's**: count it once per load key | F5 |
| time | `UnloadingTime` | `DateTimeOffset` | `Load/UnloadingTime`, in UTC | F1, F5 |
| | `ForwardingCreationTime` | `DateTimeOffset` | `ForwardedProductionHeader/CreationDate`, in UTC | F1, latest description |
| landing | `LocationKey` | `int` | `PartialLoad/LocationKey` | F1 |
| | `LocationUserID`, `LocationName`, `LocationInfo` | `string` | `LocationDefinition` | F1, F2 |
| | `RoadCondition` | `string` | `LocationDefinition/RoadCondition`, as written | F1 |
| | `LocationLatitude`, `LocationLongitude` | `decimal?` | `LocationCoordinates`, negative south and west, both or neither. Usually where the forwarder stood | F1, F2 |
| | `CoordinateReferenceSystem` | `CoordinateReferenceSystem?` | `LocationCoordinates@coordinateReferenceSystem`, or `ForwardedProduction@coordinateReferenceSystem` in version 4.1; `null` without coordinates | F1 |
| delivery | `DeliveryKey` | `int` | `PartialLoad/DeliveryKey`. Safe within one document only | a document's own check |
| | `DeliveryInfo` | `string` | `DeliveryDefinition`, free text as written. In Sweden usually the assortment code | F1, F2, F4 |
| | `DeliveryDestination` | `string` | `DeliveryDefinition` | F2 |
| | `DeliveryName`, `DeliveryUserID`, `DeliveryVersion` | `string` | `DeliveryDefinition` | F1, F2 |
| | `DeliveryDensity` | `decimal?` | `DeliveryDefinition/Density`, kg/m³ | F6 |
| | `DeliveryDensityCategory` | `string` | `Density@densityCategory` (older documents) or `ForwardingVolumeCategory` (V4p1), as written | F6 |
| | `DeliveryEstimationMethod`, `DeliveryEstimationUnit` | `string` | `DeliveryEstimation`, as written (R51) | F6 |
| object | `OperationalContractNumber` | `string` | `ObjectDefinition/ContractNumber`, through the landing | all |
| | `ObjectKey` | `int` | `LocationDefinition/ObjectKey` | F1, F3 |
| | `ObjectName`, `ObjectUserID` | `string` | `ObjectDefinition` | F1 |
| trip | `LoadNumber` | `long` | `Load/LoadNumber` | F5 |
| | `OperatorKey` | `int` | `Load/OperatorKey` | F5 |
| | `OperatorBusinessName`, `OperatorUserID` | `string` | `OperatorDefinition` | F5 |
| machine | `MachineUserID`, `MachineOwnerID`, `LoggingContractorBusinessID` | `string` | `Machine` | F5 |
| units | `VolumeUnit`, `WeightUnit` | `string` | `ForwardedProduction@volumeUnit`, `@weightUnit` (R50) | F1, F2 |

### `ObjectEnd`: forwarding on one machine's object has ended

StanForD identifies it by `MachineKey` and `ObjectKey`, which can repeat across contracts: remove copies by them and the
contract (R52). Spec 005 removed `Id`, which joined them.

The name is ours, not StanForD's: StanForD has an optional `EndDate` in `ObjectDefinition`, "mandatory when object is
finished". The doc comment says so (R40).

| Region | Member | Type | From StanForD | Serves |
|---|---|---|---|---|
| identification | `MachineKey` | `string` | as above | F3 |
| | `ObjectKey` | `int` | `ObjectDefinition/ObjectKey` | F3 |
| time | `EndDate` | `DateTimeOffset` | the `EndDate` element itself (R40), in UTC | F3 |
| | `StartDate` | `DateTimeOffset?` | `ObjectDefinition/StartDate`, in UTC. May be the document's own time (R40) | F3 |
| | `ForwardingCreationTime` | `DateTimeOffset` | as above | F3 |
| object | `OperationalContractNumber`, `ObjectName`, `ObjectUserID` | `string` | `ObjectDefinition` | F3 |
| machine | `MachineUserID`, `MachineOwnerID`, `LoggingContractorBusinessID` | `string` | `Machine` | F3 |

## Read, but never come out

| Type | Package | Kept until | Gives |
|---|---|---|---|
| `ForwardedProduction` (root) | Forwarding | the document ends | units |
| `ForwardedProductionHeader` | Forwarding | the document ends | creation time |
| `LocationDefinition`, `DeliveryDefinition` | Forwarding | the document ends | landing, delivery |
| `Load` | Forwarding | its last partial load | trip |
| `LocationCoordinates`, `DeliveryEstimation`, `DeliveryDensity` | Forwarding | copied at once | parts of the two definitions |
| `LoadVolume`, `LoadGreenMass`, `LoadNumberOfItems` | Forwarding | copied at once | amounts |
| `Latitude`, `Longitude` | Forestry.StanForD (moved, R43) | copied at once | coordinates |
| `Machine`, `ObjectDefinition`, `OperatorDefinition` and the other shared definitions | Forestry.StanForD | the document ends | machine, object, operator |

`ObjectDefinition` gains `StartDate` (`DateTimeOffset?`).

## Rules

| Rule | When broken |
|---|---|
| Machine key, load key, partial load key, unloading time, creation date exist | Fails, naming what is missing (FR-013) |
| Landing, its object, delivery and operator are defined before the load | Fails, naming the key (FR-013) |
| The load has an operator key and a load number, and the machine a user id, which StanForD requires | Fails by default; warns or is ignored if configured, each with its own setting. The number is then 0, the text empty |
| Contract number exists | Warns, fails or is ignored, as configured |
| Machine key is a GUID | Ignored by default; warns or fails if configured |
| Category of volume, weight or items, or north/south, east/west, is known | Fails, or ignored if configured (FR-014) |
| Same category twice in one partial load | Fails (R46) |
| Anything else is missing | Stays `null` or empty (FR-011) |
