# Forestry StanForD

This library flattens [StanForD](https://www.skogforsk.se/) documents into telemetries for big data analysis
([what a telemetry is](../../../README.md#telemetry-monitoring-and-observability)).
StanForD is the XML standard published by Skogforsk for exchanging forest machine data; the SDK's
[README](../../../README.md#scandinavian-stanford) explains why it is where the SDK starts.

Production StanForD is big data: machines produce documents every day, and some are very large. The
analysis is grouped, usually by an actor (an operator or production planner), a device (a machine) and
a contract. So instead of mirroring StanForD's deep XML hierarchy as C# objects, this package
flattens each document into self-contained telemetries, which feed a client's pipeline on the way to a big
data resource. The SDK's [README](../../../README.md#big-data-clients) explains the whole path.

It is built on [Forestry.Serialization](../../serialization/Forestry.Serialization/README.md) and its XML
format package, and is also an example of how to flatten a standard with them: everything
StanForD-specific lives in this package's telemetry types and policies, nothing in the deserialization core.
For how it is put together, see [ARCHITECTURE.md](ARCHITECTURE.md).

## Flattening a document

One call sets up the options; then deserialize as with any Forestry.Serialization format. `Stem` and
`Log` are the only metrics, and the only telemetries that come out, in completion order (a stem's logs before
the stem):

```csharp
using Forestry.Serialization;
using Forestry.Serialization.Xml;
using Forestry.StanForD;

DeserializeXmlOptions options = new DeserializeXmlOptions().AddHarvesting();

await using FileStream file = File.OpenRead("harvest.hpr");

await foreach (Telemetry telemetry in TelemetrySerialization.DeserializeAsync(file, options, cancellationToken))
{
    if (telemetry.Is<Stem>())
    {
        Stem stem = telemetry.AsType<Stem>();
        // identification: stem.Id, stem.OperationalContractNumber, stem.MachineUserID
        // metrics:        stem.DBH, stem.BaseMachineLatitude
        // dimensions:     stem.HarvestingCreationTime, stem.SpeciesGroupName
    }
}
```

`TelemetrySerialization.Deserialize(xml, options)` reads a `string` or UTF-8 bytes synchronously. Use one
options instance per concurrent deserialization (Forestry.Serialization's policies serve one enumeration
at a time).

## Writing stems and logs

`AddHarvesting()` also sets up any format's serialize options: it adds `Stem` and `Log` and the
StanForD enum converters, so enums are written as their StanForD texts (e.g. `"Top break"`) whatever
the format's own enum form. With
[Forestry.Serialization.JsonLines](../../serialization/Forestry.Serialization.JsonLines/README.md),
one line per telemetry, a file per telemetry type:

```csharp
SerializeJsonLinesOptions writing = new SerializeJsonLinesOptions().AddHarvesting();

using FileStream stems = File.Create("stems.jsonl");
using FileStream logs = File.Create("logs.jsonl");

foreach (Telemetry telemetry in TelemetrySerialization.Deserialize(xml, options))
{
    TelemetrySerialization.Serialize(telemetry, telemetry.Is<Stem>() ? stems : logs, writing);
}
```

Reading StanForD texts is tolerant: a text with or without its spaces, in any case, reads to the
member (`"TopBreak"`, `"top break"`). The tests make the round trip, HPR XML → stems and logs → JSON
Lines → parsed and compared member by member, on a fragment and on real documents.

## What a telemetry gives you

Stem and Log show what a machine's metrics expose. So that each telemetry is self-contained, every Stem and
Log telemetry has three kinds of members:

- **Identification**: `Id` is `{operational contract number}-{machine user id}-{stem key}` on a stem, with
  `-{log key}` added on a log; the parts are there on their own too (`OperationalContractNumber`,
  `MachineUserID`, `StemKey`, `LogKey`). **It is not a global identifier**; see "Identification" below.
- **Metrics**: on a log, the machine's three volumes, eight diameters and length, told apart by their
  StanForD categories; on a stem, signed coordinates, altitude, boom positions and DBH. A measurement a
  log does not have stays 0, "not measured". Units are the document's (`DiameterUnit`, `LengthUnit`,
  `VolumeUnit`), not converted.
- **Dimensions**: `HarvestingCreationTime`, when the machine created the document, in UTC (documents
  are incremental, so this is as close to the cut time as the document allows); the object, sub-object, species group, operator, machine and (on a log) product and
  destination, with their names and StanForD identifiers. They are copied onto every telemetry, a stem's onto
  its logs too, so no query needs a join.

Every member is a single value.

## How the code is organized

The source is grouped by the same terms, in folders under `src/`; the namespace is `Forestry.StanForD`
throughout:

- **`Metrics`**: `Stem` and `Log`, the telemetries that come out.
- **`Dimensions`**: the object, species group, product and operator definitions and the machine, read
  so their names and identifiers can be copied onto every metric telemetry. They never come out themselves.
- **`Parts`**: telemetries that only carry values one level down, such as a log's volumes and diameters or a
  stem's coordinates, whose policies copy them onto their parent.
- **`Policies`**: identification, the document's creation time and object, conditional mapping and dimensions, per telemetry type.

The split also shows what stays shared once Harvesting moves to
[Forestry.StanForD.Harvesting](../Forestry.StanForD.Harvesting/README.md). Metrics depend on the
message: Stem and Log are harvesting metrics, while forwarding has loads. So the metrics, the
Harvesting header and their policies move. Dimensions and parts are shared by StanForD's production
messages, so they stay here.

## Choices

```csharp
DeserializeXmlOptions options = new DeserializeXmlOptions()
    .AddHarvesting(harvesting => harvesting.Unmatched = UnmatchedOccurrence.Ignore);
```

- **Unmatched categories**: a volume, diameter, boom position or coordinate whose StanForD category
  matches no member fails by default (`UnmatchedOccurrence.Fail`), naming the element and its
  categories, so nothing is silently dropped. `Ignore` skips it instead.
- **Operator measurements** (M2, beside the machine's M1) are ignored deliberately for now (#109).

## Failing fast

Deserialization throws an `InvalidDataException`, naming the stem or log and what is missing, when:

- a stem or log has no machine user id before it, or a log is not inside a stem;
- a stem or log refers to an object, species group, operator or product the document has not defined
  before it (a sub-object is the exception, see "Known problems");
- the header has no creation date, a stem has no object key, or its object has no contract number (the
  stem cannot be identified; real documents have such objects);
- a measurement matches no member (by default), or two occurrences set the same member;
- a product has more than one destination.

## Samples

[`samples/stanford/`](../../../samples/stanford/README.md) holds real-shaped Harvesting, Forwarding and
quality-control documents, masked so that no device, actor, contract or place can be identified, and a
runnable sample that turns the Harvesting ones into stems and logs as JSON Lines, up to a cap:

```powershell
dotnet run --project samples/stanford/harvesting/src -- --cap 100
```

A stem and one of its logs, as it writes them (shortened; the values are masked):

```json
{"Id":"03686400-3261-618729","StemKey":618729,"OperationalContractNumber":"03686400","MachineUserID":"3261","ProcessingCategory":"SingleTreeProcessing","BaseMachineLatitude":51.228613492196,"BaseMachineLongitude":-24.1432407935713,"DBH":577,"HarvestingCreationTime":"2026-01-12T12:59:20.6622558+00:00","ObjectName":"Object 1", …}
{"Id":"03686400-3261-618729-1","LogKey":1,"StemKey":618729,"OperationalContractNumber":"03686400","MachineUserID":"3261","MachineVolumeOverBark":1.3707590,"MachineVolumeUnderBark":1.2354840,"MachineVolumePrice":1.2354840,"MachineLength":551,"MachineDiameterButtOverBark":707, …}
```

The coordinates are on open water in the North Atlantic: masking moves every forest object there.

## Duplicates across documents

A Harvesting document repeats the previous document's last stem. Both copies carry the same `Id`, with
different creation times; remove duplicates downstream by `Id` (e.g. the latest by
`HarvestingCreationTime`).

## Identification

**StanForD has no global identifier for a stem or a log.** Every key it gives is unique only within a
scope of its own:

| Part | Set by | Unique within |
|---|---|---|
| `StemKey`, `LogKey` | the machine | the machine's own `MachineKey` (a stem key resets when that changes); a log key within its stem |
| `MachineKey` | the machine | meant as a GUID, but machines write other values (most real ones are 18 digits) and nothing registers it; StanForD itself tells users of the data to identify a machine by its `MachineUserID` instead. **Not read.** |
| `MachineUserID` | a person or business, likely the logging organisation | that organisation, at best |
| `OperationalContractNumber` | the forest industry | likely the Swedish forest industry, not globally |

So `Id` = `{operational contract number}-{machine user id}-{stem key}[-{log key}]` is as unique as these
parts together, which is never global: two organisations can give their machines the same user id. A
part holding a dash can also make two identifiers the same text, since the parts are not escaped.
Ingesting into one big-data store needs a scope of its own around `Id` (for example the sender or the
organisation). Registers that do identify machines, such as the one behind Sender's `var2990_t2`
extension at Biometria, are outside StanForD and outside this package.

## Known problems

- **No global identifier.** `Id` is unique only within the scopes of its parts; see "Identification".

- **A stem refers to a sub-object its document does not define.** Seen in real Harvesting documents: in
  one contract, six documents hold thousands of stems whose `SubObjectKey` only an earlier document of
  the contract defines. Why the machine leaves the definition out is **not known yet**. Until it is, such
  a stem keeps its `SubObjectKey`, its `SubObjectName` and `SubObjectUserID` stay empty (on its logs
  too), and deserialization does not fail; the industry's own reporting reads these documents the same
  way. A stem whose object is not defined still fails. See `DimensionTests` and #155.

## Scope

- **Harvesting (`hpr`) only.** Harvesting holds the most valuable metrics (the value of cut products,
  how much of a contract has been cut over time) and the widest range of questions. Forwarding, Quality
  and Production Instructions documents are out of scope for now.
- **The latest schema version only**, V4p1, for the POC; the document's version is not checked. The
  real documents tested against are version 3.5.
- **XML only.** StanForD's older, non-XML format is out of scope.
- **Production, not monitoring.** Work time, fuel and machine effectiveness are in StanForD's
  operational monitoring (MOM) documents; the commercial chain (agreements, production plans, actor
  perspectives) is Biometria's. Neither is read here.

## Status

Spec 001 ([#90](https://github.com/ForestryAI/forestry-sdk-for-net/issues/90)) is implemented: Stem
and Log telemetries with identification, the document's creation time, conditional mapping of measurements, dimensions and
stem metrics, tested against handwritten fragments and real Harvesting documents. Spec 002
([#155](https://github.com/ForestryAI/forestry-sdk-for-net/issues/155)) added the masked samples, which
changed identification (no machine key, no global identifier) and found the gaps in "Known problems". Serialization
spec 005 added writing them (StanForD enum texts) and the round trip to JSON Lines. It is a working
example, fragile in places: see #110 (element names shared by a telemetry type and a member, and telemetries matched
anywhere in the document) and #109 (operator measurements). Performance is a later specification.

`schemas/` holds Skogforsk's StanForD 2010 schemas at V4p1: every message (Harvesting's
`HarvestedProduction` included), the common definitions and the envelope, each also without
documentation.

## Tests

```bash
dotnet test sdk/stanford/Forestry.StanForD/test/Forestry.StanForD.Tests.csproj
```

The tests read small handwritten Harvesting fragments (`test/Fragments/`). The real-document tests (end
to end, the round trip to JSON Lines) read the masked samples, `samples/stanford/documents/*/harvesting/`,
so they run in CI too (StanForD spec 002, #155). With `STANFORD_HPR_FOLDER` naming a local folder of real
documents (`*.hpr`, `*.hpr.xml`, `*.hpr.gz`) they read that folder instead, and a further test compares
each masked sample with its original; real documents hold personal data and are never committed.
