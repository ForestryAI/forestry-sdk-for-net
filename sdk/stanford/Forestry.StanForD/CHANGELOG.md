# Release History

## 1.0.0-beta.1 (Unreleased)

### Breaking Changes
- Harvesting moves into a package of its own, [Forestry.StanForD.Harvesting](../Forestry.StanForD.Harvesting/README.md): `Stem`, `Log`, `HarvestedProductionHeader`, their parts, `CuttingReason`, `ProcessingCategory`, `CoordinateReferenceSystem`, `HarvestingOptions` and `AddHarvesting()`, now in namespace `Forestry.StanForD.Harvesting`. This package keeps what StanForD's production messages share: the machine, the common definitions, their parts and policies (StanForD spec 003 US1, #188).
- `Id` is `{operational contract number}-{machine user id}-{stem key}[-{log key}]` (was `{machine key}-{stem key}[-{log key}]`), and `MachineKey` is removed from `Stem`, `Log`, `Machine` and the definitions: StanForD has no global identifier for stems or logs, machines write machine keys that are not GUIDs (most real ones are 18 digits), and StanForD tells users of the data to identify a machine by its `MachineUserID`, now required. A stem of an object without a contract number fails: it cannot be identified. Definitions' `Id` is `{machine user id}-{key}`. `Identification.Format` takes the new parts. See the README's "Identification" (#155).
- The partitioning region is gone: `OperationalContractNumber` and `MachineUserID` are identification, `HarvestingCreationTime` a dimension; `StemPartitionPolicy` and `LogPartitionPolicy` are `StemDocumentPolicy` and `LogDocumentPolicy` (#155).
- `Stem.ContractNumber` and `Log.ContractNumber` are renamed `OperationalContractNumber`: StanForD's contract number is the operational contract the machine works under, one of possibly several under the financial contract between the forest's seller and buyer (#155). It keeps StanForD's element name (`[XmlElementName("ContractNumber")]`).
- `Stem.Latitude`, `Longitude` and `Altitude` are renamed `BaseMachineLatitude`, `BaseMachineLongitude` and `BaseMachineAltitude`, and take only the base machine's position: a stem's other `StemCoordinates`, such as the crane tip's ("Crane tip position when felling the tree") or, in StanForD 2010 version 4, the attachment center's, are ignored instead of failing as a second latitude (#155).
- Stem, Log and the definition types now extend `Forestry.Serialization.Telemetry` (was `Forestry.Deserialize.Row`): the package it builds on is renamed Forestry.Serialization and *row* is renamed *telemetry* (#142). Entries below keep the names they were written with.
- The StanForD enum converter overrides `Read` (was `Convert`), following Forestry.Serialization's converters (spec 004, #144).

### Features Added
- `AddStanForD()` registers the machine, the definitions, their parts and their policies, with `StanForDOptions` for settings to come; a message package's options call it first (#188).
- `StanForDContext` finds the machine, its user id, an object or a definition in the deserialization context for a message package's metrics, failing as before when one is missing; `StanForDEnumConverter<TEnum>` and `StanForDCategoryAttribute.Members<T>()` are public for message packages (#188).
- A stem of a sub-object its document does not define (real documents hold stems of sub-objects only their contract's earlier documents defined) keeps its `SubObjectKey`, with `SubObjectName` and `SubObjectUserID` empty, instead of failing. A known problem whose cause is not known yet; see the README's "Known problems" (#155).
- `[StanForDCategory(element, attribute, values…)]` on `Stem` and `Log` members names the StanForD element and the attribute values each takes: a stem's coordinates by `receiverPosition`, a log's volumes by `logVolumeCategory`, its diameters by `logDiameterCategory`; the policies read their mappings from it (#155).
- `Log.MachineVolumeOverBarkEstimated`, `MachineVolumeUnderBarkEstimated` and `MachineVolumePriceEstimated`, from StanForD "m3sobEstimated", "m3subEstimated" and "m3 (price) Estimated": a log has measured or estimated volumes, not both (#155).
- `AddHarvesting()` for any `SerializeOptions`: `Stem` and `Log` written with their enums as StanForD texts (`[EnumMemberName]`, e.g. `Top break`), whatever the format's enum form; reading also accepts a text without its spaces or in another case (serialization spec 005 US2, #150).
- A StanForD Harvesting document makes the round trip to JSON Lines, tested on a fragment and real documents (serialization spec 005 US5, #153).
- `HarvestingOptionsExtensions.AddHarvesting()` sets up `DeserializeXmlOptions` to shred StanForD
  Harvesting (`hpr`) documents into `Stem` and `Log` rows, the only rows that come out (spec 001, #90).
  The header, the machine, the common definitions and the elements that carry measurements are read
  as rows that never come out, and their policies set the stems and logs.
- Identification (#93): every stem and log carries `MachineKey`, its keys and a global `Id`,
  `{machine key}-{stem key}[-{log key}]` with the machine key as a GUID without dashes
  (`Identification.Format`). A missing machine key, or a reference to an object, sub-object, species
  group, operator or product the document has not defined before it, throws `InvalidDataException`.
- Partitioning (#94): `HarvestingCreationTime`, the header's creation date in UTC, and `ContractNumber`
  on every stem and log. A missing creation date or object key throws.
- Conditional mapping (#95): a log's three volumes, eight diameters and length are set from their
  StanForD categories, machine (M1) measurements only. A category matching no member throws by
  default, or is ignored with `HarvestingOptions.Unmatched = UnmatchedOccurrence.Ignore`; a member
  set twice throws. Operator (M2) measurements are ignored (#109).
- Dimensions (#98): every stem and log carries its stem number, object, sub-object, species group
  (name, info, user id, version), operator, machine user id and logging contractor; logs also their
  product (name, info, user id, version) and destination. Dimensions are copied onto each row, so no
  query needs a join.
- Stem metrics (#108): signed coordinates (north and east positive), altitude, coordinate reference
  system, boom angle and extension when felling and at the last log cut, and DBH.
- `StanForDEnumConverter<TEnum>` reads StanForD texts with spaces (e.g. "Other manual") into the
  package's enums (`CuttingReason`, `ProcessingCategory`, `CoordinateReferenceSystem`).
- `schemas/` holds the StanForD 2010 schemas at V4p1.

### Behavior Changes
- The package now references `Forestry.Deserialize.Xml` and is a shipping library.

### Other Changes
- Uses Forestry.Deserialize.Xml's renamed attributes, `XmlAttributeName` and `XmlElementText`
  (Forestry.Deserialize spec 003, #127); no behavior change.

### Breaking Changes
- `MachineType`, `DiameterUnitType` and `ValidationExtensions`, `System.Xml.Serialization` types from
  before the row model, are removed. They were never released.

### Known Issues
- A row type and a member sharing an element name are not rejected by Forestry.Deserialize, and row
  types match their element name anywhere in a document; `Latitude` and `Longitude` rely on the first,
  and coordinates outside `StemCoordinates` are ignored for the second (#110).
