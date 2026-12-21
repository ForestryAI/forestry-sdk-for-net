# ARCHITECTURE.md — Forestry StanForD

## 1. Purpose

**Forestry.StanForD** holds what StanForD's production messages share, so that each message's own package
(**Forestry.StanForD.Harvesting** for `hpr`, **Forestry.StanForD.Forwarding** for `fpr`) turns its documents into flat
telemetries ready for big data analysis. StanForD is the XML standard published by [Skogforsk](https://www.skogforsk.se/) for
exchanging forest machine data.

Production StanForD is big data: every working machine produces documents every day, and documents
from live machines can be very large. The analysis it feeds is grouped, usually by an actor (an
operator, a machine, a contract and the parties behind it), over time. So the package does not mirror
StanForD's hierarchy as C# objects; it shreds each document into flat telemetries whose members could become
columns in a column-based format.

The final format is up to the user. Defining Log and Stem telemetry types does not make Parquet the end
format: telemetries can just as well be written as JSON, CSV or another format, or used directly by an
application rather than for ADX analysis. The guiding principles below are those of this POC, which
targets ADX.

The package is also an example of shredding a standard with Forestry.Serialization: everything
StanForD-specific is a telemetry type or a policy here, nothing in the deserialization core.

## 2. Guiding Principles

**Deserialization from XML to a big data format.** The target is not an object model of the document
but telemetries that suit a column-based format. In this POC that is [Parquet](https://www.databricks.com/blog/what-is-parquet),
read by Azure Data Explorer (ADX) through
[external tables over Azure Blob Storage](https://learn.microsoft.com/en-us/azure/data-explorer/external-azure-storage-tables-query).
Kusto queries are fastest against cached ADX data, next fastest against partitioned Parquet. A telemetry
type is therefore flat, like a record, with members that are single values: primitives, enums or
single-value structs (e.g. `Guid`, `DateTimeOffset`).

**Only Stem and Log come out.** Everything standard in the common definitions becomes Stem and Log
dimensions, copied onto every telemetry (a stem's onto its logs too) rather than joined: Kusto avoids joins,
and Parquet stores a document's repeated values as ranges.

**Analytics by group, usually an actor.** Questions are asked per contract, then a time period, then a
few predefined perspectives (coordinator, receiver, contractor). Which members a telemetry carries follows
from those queries, collected and grouped in `specs/001-harvesting-telemetries/queries.md` (#97), not from
what the schema happens to offer. Only what the Harvesting document holds is in scope; the commercial
chain is papiNet's, work time and fuel are StanForD's operational monitoring (MOM).

**Every telemetry is identified, but never globally.** StanForD has no global identifier for a stem or a
log (README, "Identification"):
- A machine's own key is meant as a GUID, but machines write other values and nothing registers it;
  StanForD tells users of the data to use its **User Id**, set by a person or business. The machine key
  is not read.
- Stem keys are created by the machine, unique only for its own key; log keys restart for every stem.
- Common definitions (object, species group, product, operator) are external entities loaded into the
  machine. Their **User Id** is the external reference; their **key** is a running number created by
  the machine.
- So `Id` is `{operational contract number}-{machine user id}-{stem key}` on a stem, with `-{log key}`
  on a log: unique within the Swedish forest industry at best (StanForD spec 002, #155).

**Every telemetry carries its document's creation time.** Stems and logs have no timestamp of their own,
and an object's start date is set once (findings-us5.md). Documents are incremental, so the header's
creation date, in UTC, is as close to the cut time as the document allows: `HarvestingCreationTime`.
How a store partitions telemetries (by time, by contract) is the store's choice, not this package's. A
document repeats the previous document's last stem; both copies share an `Id` and are removed
downstream.

**Conditional mapping.** StanForD repeats elements by name and tells them apart by attributes:
`LogVolume` three times by `logVolumeCategory` and `logMeasurementCategory`, `LogDiameter` eight times by
`logDiameterCategory` under a `LogMeasurement`, `BoomPositioning` twice by `boomPositioningCategory`.
Each such element is read as a telemetry of its own, and its policy sets the matching member of the telemetry it
belongs to. Only machine measurements (M1) are read; operator measurements (M2) are ignored for now
(#109).

**Document size affects only time.** Deserializing a large document must not change CPU or memory use
per telemetry, only how long the enumeration takes. What is held is the open telemetries and the kept common
definitions, never stems or logs (measuring it is a later specification).

## 3. Scope

- **In**: StanForD 2010 Harvesting (`hpr`) and Forwarding (`fpr`) documents in XML, read with telemetry types following the latest
  schema version, V4p1; the document's version is not checked (the real documents tested are 3.5).
- **Out**: the other StanForD document families (Quality, Production Instructions);
  StanForD's older, non-XML format; writing telemetries to storage (the Azure Blob sink is later work);
  extension elements, which belong to the program that wrote them.

## 4. Module Boundaries

- **`Forestry.StanForD`**: this package. What the production messages share: the machine, the common
  definitions and their parts and policies, set up with `AddStanForD()`; and the tools a message package builds
  on (`StanForDContext`, `Identification`, `[StanForDCategory]`, `StanForDEnumConverter<TEnum>`,
  `UnmatchedOccurrence`). Coordinates are shared too: `Latitude`, `Longitude` and `CoordinateReferenceSystem`.
- **`Forestry.StanForD.Harvesting`**: Harvesting's metrics (`Stem`, `Log`), its header, their parts, enums and
  policies, set up with `AddHarvesting()`, which calls `AddStanForD()` first. It references this package
  (constitution A1, StanForD spec 003).
- **`Forestry.Serialization` / `Forestry.Serialization.Xml`**: the deserialization package and its XML
  media package (spec 002, the deserialization context). They read the document, build telemetries, keep telemetries
  in the deserialization context and call the policies (`Construct`, `Set`, `Complete`, `Clear`).
  Forestry.StanForD references `Forestry.Serialization.Xml`.
- **`Forestry.StanForD.Forwarding`**: Forwarding's metrics (`PartialLoad`, `ObjectEnd`), their parts, landings,
  deliveries and policies, set up with `AddForwarding()`, built on this package the same way, and never on Harvesting
  (constitution A1, spec 004).
- **Later**: a package per further message.

**Stability:** POC, a working example; fragile in places (section 7).

## 5. Core Contracts

### 5.1 Telemetries

| Package | Kind | Telemetries | Comes out |
|---|---|---|---|
| Harvesting | Enumerated | `Stem`, `Log` | yes |
| Harvesting | Header | `HarvestedProductionHeader` (kept until the end) | no |
| StanForD | Machine | `Machine` (open around every metric) | no |
| StanForD | Common definitions | `ObjectDefinition`, `SpeciesGroupDefinition`, `OperatorDefinition`, `ProductDefinition`, `SubObject` (kept until the end) | no |
| StanForD | Parts of definitions | `ContactInformation`, `ClassifiedProductDefinition`, `ProductDestination`, `LoggingContractor` (copied onto their definition or machine) | no |
| Harvesting | Log measurements | `LogVolume`, `LogMeasurement`, `LogDiameter` (copied onto the open log) | no |
| Harvesting | Stem metrics | `StemCoordinates`, `BoomPositioning`, `SingleTreeProcessedStem` (copied onto the open stem) | no |
| Forwarding | Enumerated | `PartialLoad`, `ObjectEnd` | yes |
| Forwarding | Root and header | `ForwardedProduction`, `ForwardedProductionHeader` (kept until the end) | no |
| Forwarding | Landings and deliveries | `LocationDefinition`, `DeliveryDefinition` (kept until the end) | no |
| Forwarding | Trip | `Load` (open around its partial loads) | no |
| StanForD | Coordinates | `Latitude`, `Longitude` (registered by the message package, which copies them, signed, onto its metric) | no |

Members and their StanForD sources: `specs/001-harvesting-telemetries/data-model.md` and
`specs/004-forwarding/data-model.md`.

### 5.2 Policies

All act when a telemetry completes (`Complete`), in each package's `src/Policies/`. `MachinePolicy`,
`CommonDefinitionPolicy<T>` and the definition part policies are this package's; the others are Harvesting's.

| Policies | Story | What they do |
|---|---|---|
| `MachinePolicy`, `CommonDefinitionPolicy<T>`, `StemIdentificationPolicy`, `LogIdentificationPolicy` | #93 | Keep definitions out and in the context; set the contract, machine user id, keys and `Id`; fail on a missing machine key or an undefined reference |
| `HeaderPolicy`, `StemDocumentPolicy`, `LogDocumentPolicy` | #94 | Set `HarvestingCreationTime` (UTC), `ObjectName` |
| `LogVolumePolicy`, `LogMeasurementPolicy`, `LogDiameterPolicy` | #95 | Set the log's volumes, diameters and length by category |
| Definition part policies, `StemDimensionPolicy`, `LogDimensionPolicy` | #98 | Copy dimensions onto stems and logs |
| Stem metric policies | #108 | Set signed coordinates, altitude, coordinate reference system, boom positions, DBH |

### 5.3 Options

`AddStanForD(Action<StanForDOptions>? configure)` adds the machine, the definitions, their parts and their
policies. One options object reads one message: a second call on the same options throws. Harvesting's `AddHarvesting(Action<HarvestingOptions>?
configure)` calls it, then adds its own telemetry types, the StanForD enum converter
(`StanForDEnumConverter<TEnum>`, for texts such as "Other manual") and its policies.
`HarvestingOptions.Unmatched` decides what happens to a category matching no member: `Fail` (default)
or `Ignore`.

## 6. Schema Findings

`schemas/` holds Skogforsk's StanForD 2010 schemas at the latest version, V4p1, for the POC: every
message (Harvesting's `HarvestedProduction` included), the common definitions and the envelope, each
also in a `_no_documentation` variant (2026-11-13; the older common-definitions versions `V1p0` to
`V4p0` were removed). Found while they were here, verified by comparing type names, not assumed:
`V4p0`→`V4p1` is purely additive (7 new types), but `V3p6`→`V4p0` removed 13 types and three earlier
version bumps each removed at least one. A type built against an older version is not assumed valid
against `V4p1` without checking.

Findings from real documents (findings-us5.md and the end-to-end test): the object start date is set
once; documents are incremental and repeat the previous document's last stem; the boom extension is
often 65535, the schema's default value; a `Latitude` also appears in species groups' bark functions.

## 7. Status / POC Debt

- Spec 001 (#90) is implemented and passes against real Harvesting documents.
- Spec 003 (#188) is under way: Harvesting moved into Forestry.StanForD.Harvesting (US1); identification by
  StanForD's keys follows.
- Spec 004 adds Forwarding: both metrics and the sample are built; the package is not released.
- **#110**: a telemetry type and a member sharing an element name are not rejected (Forestry StanForD relies
  on it for `Latitude` and `Longitude`), and telemetry types match their element name anywhere in the
  document (handled for coordinates by ignoring those outside `StemCoordinates`).
- **#109**: operator (M2) measurements are ignored.
- Enum conversion lives here until Forestry.Serialization converts enums.
- The schema version window and its check wait until after the POC.
- Performance on large documents is not measured yet (a later specification).

## 8. Anti-Goals

- Not an object model of StanForD: no hierarchical C# types mirroring the XML.
- Not a general XSD-to-C# compiler.
- Not a storage writer: telemetries are handed to whoever enumerates them.
- Does not read StanForD's older, non-XML format.

## 9. Related Work Items

- Feature #90: StanForD deserialization (spec 001)
  - #91 US1 C# engineering
  - #93 US2 Identification
  - #94 US3 Partitioning
  - #95 US4 Conditional mapping
  - #96 US5 When Harvesting values are updated (closed early)
  - #97 US6 Collect and group queries
  - #98 US7 Log and Stem dimensions
  - #108 US8 Stem metrics
- Feature #99: Forestry.Serialization spec 002, the deserialization context this package builds on
- Backlog: #109 operator (M2) measurements, #110 element names shared by a telemetry type and a member
