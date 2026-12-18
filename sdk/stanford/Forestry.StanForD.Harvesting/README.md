# Forestry StanForD Harvesting

This library flattens StanForD Harvesting documents (`.hpr`, `HarvestedProduction`) into `Stem` and `Log`
telemetries for big data analysis, without the client itself knowing StanForD. The SDK's
[README](../../../README.md#big-data-clients) explains the whole path from a device document to big data, and
where this package plugs in.

It is built on [Forestry.StanForD](../Forestry.StanForD/README.md), which keeps what StanForD's production
messages share: the machine, the common definitions (object, species group, operator, product) and their
policies, and the tools a message package builds on. This package holds what is particular to Harvesting.

## Install

```bash
dotnet add package Forestry.StanForD.Harvesting --prerelease
```

From [nuget.org](https://www.nuget.org/packages/Forestry.StanForD.Harvesting); `--prerelease` while the version is a release candidate.

## Why a package of its own

What a document measures depends on its message: a Harvesting document measures stems and logs, while a
Forwarding document measures loads. The dimensions those metrics are copied with (object, species group,
product, operator, machine) are shared by all of StanForD's production messages. So the shared part stays in
Forestry.StanForD, and each message gets its own package, starting with this one.

## What it holds

- **Metrics**: `Stem` and `Log`, the only telemetries that come out. They extend Forestry.StanForD's `Metric`; the
  header and the parts extend `Telemetry` for a mechanical reason (deserialization materialises only telemetries),
  giving the metrics their values without being written out.
- **The header**: `HarvestedProductionHeader`, whose creation date every stem and log carries.
- **Parts**: the telemetries that carry a stem's or a log's values one level down (`StemCoordinates`,
  `BoomPositioning`, `LogVolume`, `LogDiameter`, …), whose policies copy them onto their stem or log.
- **Policies**: identification, the document's creation time and object, conditional mapping of measurements,
  stem metrics and the dimensions copied onto stems and logs.
- **Enums**: `CuttingReason` and `ProcessingCategory`, and Forestry.StanForD's `CoordinateReferenceSystem`, written as
  their StanForD texts.
- **Options**: `AddHarvesting()` and `HarvestingOptions`. `AddHarvesting()` calls Forestry.StanForD's
  `AddStanForD()` first, so a client needs only the one call.

The namespace is `Forestry.StanForD.Harvesting`. What it shares with other messages, such as `UnmatchedOccurrence` and
`PolicyReaction`, is in `Forestry.StanForD`.

## Flattening a document

One call sets up the options; then deserialize as with any Forestry.Serialization format. Stems and logs come
out in completion order (a stem's logs before the stem):

```csharp
using Forestry.Serialization;
using Forestry.Serialization.Xml;
using Forestry.StanForD.Harvesting;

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
options instance per concurrent deserialization (Forestry.Serialization's policies serve one enumeration at a
time).

## Writing stems and logs

`AddHarvesting()` also sets up any format's serialize options: it adds `Stem` and `Log` and the StanForD enum
converters, so enums are written as their StanForD texts (e.g. `"Top break"`) whatever the format's own enum
form. With [Forestry.Serialization.JsonLines](../../serialization/Forestry.Serialization.JsonLines/README.md),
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

Reading StanForD texts is tolerant: a text with or without its spaces, in any case, reads to the member
(`"TopBreak"`, `"top break"`). The tests make the round trip, HPR XML → stems and logs → JSON Lines → parsed and
compared member by member, on a fragment and on the masked samples.

## What a telemetry gives you

So that each telemetry is self-contained, every Stem and Log has three kinds of members:

- **Identification**: `Id` is StanForD's by default, the machine's `MachineKey` and the stem's `StemKey`,
  `{MachineKey}_{StemKey}` on a stem, with `_{LogKey}` added on a log, or another configured (see "Identification"
  below). The keys are there on their own too
  (`StemKey`, `LogKey`), and so are the machine key, the contract and the machine's user and owner ids
  (`MachineKey`, `OperationalContractNumber`, `MachineUserID`, `MachineOwnerID`), as dimensions.
- **Metrics**: on a log, the machine's three volumes, eight diameters and length, told apart by their StanForD
  categories; on a stem, the base machine's signed coordinates and altitude, the tree's when felled (the crane
  tip's, `AttachmentCenterLatitude`, `AttachmentCenterLongitude`, `AttachmentCenterAltitude`; 0 when not written),
  boom positions, DBH, and `ButtLogLength`, the machine length of its first log (0 for a stem without logs); a log
  carries its stem's `DBH` too. A measurement a log does not have stays 0, "not measured". Units are the document's (`DiameterUnit`,
  `LengthUnit`, `VolumeUnit`), not converted.
- **Dimensions**: `HarvestingCreationTime`, when the machine created the document, in UTC (documents are
  incremental, so this is as close to the cut time as the document allows); the object, sub-object, species
  group, operator, machine and (on a log) product and destination, with their names and StanForD identifiers.
  They are copied onto every telemetry, a stem's onto its logs too, so no query needs a join.

Every member is a single value.

## Identification

Stems and logs extend Forestry.StanForD's `Metric`. By default their `Id` is StanForD's, built with
`Identification.Create`:

| Metric | `Id` | e.g. |
|---|---|---|
| `Stem` | `{MachineKey}_{StemKey}` | `57455430-a8a3-4c15-91c0-3f355fb56783_618729` |
| `Log` | `{MachineKey}_{StemKey}_{LogKey}` | `57455430-a8a3-4c15-91c0-3f355fb56783_618729_1` |

This is StanForD's identification: why, its sources and its limits are in Forestry.StanForD's
[Identification](../Forestry.StanForD/README.md#identification). The machine key is used as written, whatever its
form. A stem or log whose machine has no `MachineKey` fails: it cannot be identified.

Another interpretation of which stems are the same sets `HarvestingOptions.MetricIdentification`: a
`MetricIdentification` builds a stem's and a log's `Id` once they are complete, from their members alone, after every
other policy. This package has only StanForD's;
[Forestry.ADX.StanForD](../../azure/Forestry.ADX.StanForD/README.md#identifications) has papiNet's (the machine,
object and stem keys) and Forestry AI's (the machine user id, the contract and the stem key), and sets the same one for
the upload, which leaves out stems stored before.

A wiped machine can start its stem keys again. `DBH` and `ButtLogLength`, with the stem number, are the values a copy of
a stem always repeats, so an interpretation can tell a new stem under a used key from a copy, its **fingerprint**.

### Where StanForD falls short here

Forestry.StanForD's [list](../Forestry.StanForD/README.md#where-stanfords-documentation-falls-short) applies. For
Harvesting:

- **The contract number** has no form and is optional: read as written, and a missing one warns by default
  (`HarvestingOptions.ContractNumberMissing`, see "Choices").
- **The machine key** need not be a GUID in practice: used as written, and another form is ignored by default
  (`HarvestingOptions.MachineKeyNotGuid`).
- **Required elements** show only in the schema: a stem or log fails when its machine key or the header's creation
  date is missing, naming it (see "Failing fast").
- **Keys** are typed wider than any machine needs: `StemKey`, `LogKey`, `ObjectKey` and `SubObjectKey` are `int`, and a
  wider key fails where it is read.

## Choices

```csharp
DeserializeXmlOptions options = new DeserializeXmlOptions()
    .AddHarvesting(harvesting =>
    {
        harvesting.Unmatched = UnmatchedOccurrence.Ignore;
        harvesting.MachineKeyNotGuid = PolicyReaction.Warn;
    });
```

- **A machine key that is not a GUID** (`MachineKeyNotGuid`) is **ignored by default**: StanForD asks for a GUID,
  hard coded by the manufacturer, but machines of some control systems write other forms (18 digits in the samples),
  and a client cannot change a machine's key. `Warn` writes an event, `Fail` stops the document.
- **An object without a contract number** (`ContractNumberMissing`) **warns by default**: StanForD, a global standard,
  makes the contract optional, while the Swedish market requires it. Its stems and logs are still identified, with an
  empty `OperationalContractNumber`. `Fail` stops the document, `Ignore` says nothing.
- **Unmatched categories**: a volume, diameter, boom position or coordinate whose StanForD category matches no
  member fails by default (`UnmatchedOccurrence.Fail`), naming the element and its categories, so nothing is
  silently dropped. `Ignore` skips it instead.
- **Operator measurements** (M2, beside the machine's M1) are ignored deliberately for now (#109).

A warning is an event of the `Forestry-StanForD` event source: `MachineKeyNotGuid` (1), naming the machine by its user
id, and `ContractNumberMissing` (2), naming the machine and the object key; never a key, a contract or another value
of the document. A client's logging listens with an `EventListener`, or `dotnet-trace collect --providers
Forestry-StanForD`:

```csharp
sealed class StanForDListener : EventListener
{
    protected override void OnEventSourceCreated(EventSource source)
    {
        if (source.Name == "Forestry-StanForD") EnableEvents(source, EventLevel.Warning);
    }

    protected override void OnEventWritten(EventWrittenEventArgs e) =>
        Console.WriteLine($"{e.EventName}: {string.Join(", ", e.Payload ?? [])}");
}
```

## Failing fast

Deserialization throws an `InvalidDataException`, naming the stem or log and what is missing, when:

- a stem or log has no machine key or no machine user id before it, or a log is not inside a stem;
- a stem or log refers to an object, species group, operator or product the document has not defined before
  it (a sub-object is the exception, see "Known problems");
- the header has no creation date (StanForD's schema requires it), or a stem has no object key;
- a machine key is not a GUID, or an object has no contract number, when the setting says `Fail`;
- a measurement matches no member (by default), or two occurrences set the same member;
- a product has more than one destination.

## Samples

[`samples/stanford/`](../../../samples/stanford/README.md) holds real-shaped Harvesting, Forwarding and
quality-control documents, masked so that no device, actor, contract or place can be identified, and a
runnable sample that turns the Harvesting ones into stems and logs as JSON Lines, up to a cap:

```powershell
dotnet run --project samples/stanford/harvesting/src -- --cap 100
```

A stem and one of its logs, as it writes them (shortened; the values are masked; `Id`, inherited from `Metric`, comes
last):

```json
{"MachineKey":"57455430-a8a3-4c15-91c0-3f355fb56783","StemKey":618729,"ProcessingCategory":"SingleTreeProcessing","BaseMachineLatitude":51.228613492196,"BaseMachineLongitude":-24.1432407935713,"DBH":577,"ButtLogLength":551,"OperationalContractNumber":"03686400","MachineUserID":"3261","HarvestingCreationTime":"2026-01-12T12:59:20.6622558+00:00","ObjectName":"Object 1", …, "Id":"57455430-a8a3-4c15-91c0-3f355fb56783_618729"}
{"MachineKey":"57455430-a8a3-4c15-91c0-3f355fb56783","StemKey":618729,"LogKey":1,"MachineVolumeOverBark":1.3707590,"MachineVolumeUnderBark":1.2354840,"MachineVolumePrice":1.2354840,"MachineLength":551,"MachineDiameterButtOverBark":707, …, "OperationalContractNumber":"03686400","MachineUserID":"3261", …, "Id":"57455430-a8a3-4c15-91c0-3f355fb56783_618729_1"}
```

The coordinates are on open water in the North Atlantic: masking moves every forest object there.

## How often harvesters send documents

How often a harvester sends a document is not information in circulation in the forestry industry, yet it decides how
an ingestion pipeline is built. Measured on the masked samples by creation time, per scope (a contract and a machine);
how it is measured, and its limits, are in the
[samples README](../../../samples/stanford/README.md#how-often-machines-send-documents).

<!-- transfers:harvesting -->
Harvesting (`hpr`): 246 documents of 9 contracts, January to April 2026. A sample of the masked documents in this repository, not an industry average. To measure again: `dotnet run --project samples/stanford/transfers/src -- --update`.

| Measure | Value |
|---|---|
| Documents | 246 |
| Scopes (contract × machine) | 9 |
| Contracts with more than one machine | 0 |
| Time between a scope's documents, median | 1.0 h |
| 25th / 75th / 90th percentile | 1.0 h / 3.0 h / 16.1 h |
| Under 1 minute / under 5 minutes | 3 / 5 of 237 |
| Each scope's median | 1.0 h to 6.0 h |
| Sent 06-12 / 12-18 / 18-06 (the machine's time) | 34% / 44% / 22% |
<!-- /transfers -->

## Duplicates across documents

The same stem can come out of more than one document: the copies carry the same `Id`, with different
creation times. This package does not remove them, since a client may run on several nodes at once.
[Forestry.ADX.StanForD](../../azure/Forestry.ADX.StanForD/README.md#identifications) leaves them out when uploading;
elsewhere, remove them downstream by `Id` (e.g. the latest by `HarvestingCreationTime`).

## Known problems

- **StanForD's `Id` is as unique as machine keys are.** Nothing registers them, and keys are reused against StanForD; see
  Forestry.StanForD's [Identification](../Forestry.StanForD/README.md#identification).
- **A stem refers to a sub-object its document does not define.** Seen in real Harvesting documents: in one
  contract, six documents hold thousands of stems whose `SubObjectKey` only an earlier document of the contract
  defines. Why the machine leaves the definition out is **not known yet**. Until it is, such a stem keeps its
  `SubObjectKey`, its `SubObjectName` and `SubObjectUserID` stay empty (on its logs too), and deserialization
  does not fail. A stem whose object is not defined still fails. See `DimensionTests` and #155.

## Where it is heading

Not a complete list: an idea of what is particular to Harvesting. StanForD spec 003 (#188) is under way.

### Deserialization policies, per telemetry

- **Validation** of what Harvesting requires, naming the stem or log it concerns:
  - the header's creation date is present (StanForD's schema requires it; done, see "Failing fast");
  - the machine key is present (done) and, if the setting says so, a GUID (done, see "Choices");
  - the product ID is not empty;
  - the product's destination exists, since without it the contract cannot be associated with other
    agreements.

  The machine user id and the contract number stay strings, used as written: StanForD gives them no form.
  Most of the other policies are data washing and checks that relationships exist, such as definitions being
  present before the telemetries that refer to them.
- **Operator measurements** (M2, beside the machine's M1), deliberately ignored today (#109).
- **Units**: the document's own today; converting them to one unit per column is an option to come.

### In the client, per collection or input

These happen in the client, in its observer of the deserialization (#141, #147), not in the client pipeline,
whose pipeline policies only concern one HTTP call ([Forestry.Core](../../core/Forestry.Core/README.md)).
Collections are the client's: Forestry.Serialization defines none.

- **Partition folders**, e.g. `/{year}/{month}/harvesting/{contract}/`. The keys come from each telemetry, so
  one document can land in several partitions.
- **File names per collection**, e.g. by stem key range.
- **Document checks** before deserialization, such as the StanForD version a document declares.

### Diagnostics

Rather than an answer, a Harvesting ingestion is followed through diagnostics: exceptions, metrics (documents,
stems and logs read, collections written) and events (an unmatched category, a document that failed). The first
warnings are events of `Forestry-StanForD` (see "Choices").

## What it will not do

- **No client, resource or output format.** Those belong to the clients that use this package.
- **No other messages.** Only Harvesting (`HarvestedProduction`). Harvesting quality control (`.hqc`), which
  only checks volumes, and the other production messages are out of scope.
- **No removal of duplicates**; see "Duplicates across documents".
- **No extensions.** `Extension` elements hold whatever the program that wrote them wants; they are not read.

## Tests

```bash
dotnet test sdk/stanford/Forestry.StanForD.Harvesting/Forestry.StanForD.Harvesting.slnx
```

The tests read small handwritten Harvesting fragments (`test/Fragments/`). The real-document tests (end to
end, the round trip to JSON Lines, the sample counts) read the masked samples,
`samples/stanford/documents/*/harvesting/`, so they run in CI too (StanForD spec 002, #155). With
`STANFORD_HPR_FOLDER` naming a local folder of real documents (`*.hpr`, `*.hpr.xml`, `*.hpr.gz`) they read that
folder instead, and a further test compares each masked sample with its original; real documents hold
personal data and are never committed.
