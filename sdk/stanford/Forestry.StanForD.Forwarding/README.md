# Forestry StanForD Forwarding

A forwarder collects the logs that a harvester has cut and puts them in piles by a road, at a **landing**, where trucks
fetch them. This library reads the forwarder's StanForD documents (`.fpr`, `ForwardedProduction`) to answer one question
first:

> **What has been put at which landing, for which delivery?**

Each answer is a `PartialLoad`: one delivery put at one landing, on one trip. It is flat, so it carries its landing,
contract, destination, volume, trip and machine, and no query needs a join. An `ObjectEnd` says that forwarding on an
object has ended.

It says what was **put** at a landing, not what is there now: a forwarder does not know what a truck has taken.

Free under the MIT license.

## Install

```bash
dotnet add package Forestry.StanForD.Forwarding --prerelease
```

From [nuget.org](https://www.nuget.org/packages/Forestry.StanForD.Forwarding); `--prerelease` while the version is a release candidate.

It is built on [Forestry.StanForD](../Forestry.StanForD/README.md), which keeps what StanForD's production messages
share. [Forestry.StanForD.Harvesting](../Forestry.StanForD.Harvesting/README.md) does the same for harvesters'
documents.

## Try it

From the repository's root, with the .NET SDK named in [global.json](../../../global.json):

```powershell
dotnet run --project samples/stanford/forwarding/src
```

It reads the [masked documents](../../../samples/stanford/README.md) in this repository and prints each landing, and
what is missing there:

```text
Contract 03687424, landing 1
  coordinates:     51, -26
  road condition:  not filled in
  forwarding:      no end date
  volumes from:    Manual estimation by operator

  DeliveryInfo   DeliveryDestination     m3   trips   latest unloading
  921-0          -                     15.0       1   2026-01-29 17:55

  Missing: landing name, road condition, destination of 1 delivery
```

## Reading a document

```csharp
using Forestry.Serialization;
using Forestry.Serialization.Xml;
using Forestry.StanForD.Forwarding;

List<PartialLoad> read = [];
List<ObjectEnd> ends = [];

foreach (string path in Directory.EnumerateFiles(folder, "*.fpr"))
{
    DeserializeXmlOptions options = new DeserializeXmlOptions().AddForwarding();
    await using FileStream file = File.OpenRead(path);

    await foreach (Telemetry telemetry in TelemetrySerialization.DeserializeAsync(file, options, cancellationToken))
    {
        switch (telemetry)
        {
            case PartialLoad partialLoad: read.Add(partialLoad); break;
            case ObjectEnd end: ends.Add(end); break;
        }
    }
}
```

One options object reads one kind of message: `AddForwarding()` and `AddHarvesting()` on the same one throws. A
harvester's document read this way gives nothing.

## Remove copies before adding anything up

> **Warning**: some forwarders repeat every load so far in each new document. In the samples, one control system's 95
> loads appear 5,040 times. A sum over everything that was read is far too high.

The copies of a partial load have the same machine, load and partial load key, so keep one of each:

```csharp
List<PartialLoad> partialLoads = [.. read.DistinctBy(p => (p.MachineKey, p.LoadKey, p.PartialLoadKey))];
```

This package does not remove them, since a client may run on several nodes at once. Holding everything in memory, as
here, suits an example; for real data, remove copies where the data is stored.

## What has been put at each landing

```csharp
var landings = partialLoads
    .GroupBy(p => (p.OperationalContractNumber, p.MachineKey, p.ObjectKey, p.LocationKey, p.DeliveryInfo, p.DeliveryDestination))
    .Select(delivery => new
    {
        delivery.Key,
        Volume = delivery.Sum(p => p.VolumeUnderBark),
        WithoutVolume = delivery.Count(p => p.VolumeUnderBark is null),
        LatestUnloading = delivery.Max(p => p.UnloadingTime),
    });
```

- **Group by contract, object and landing key**, not by the landing key alone: it is 1 on four of the six contracts.
- **Group by what the delivery says, never by `DeliveryKey`**: some machines start those keys again at 1 in every
  document, so one key stands for different goods.
- **A missing number is `null`, never 0.** `Sum` skips it, so count how many are missing. A 0 is one that the document
  wrote. A missing text is empty.
- **A landing can be described differently in different documents.** The sample shows the latest value that is not empty.

### Is it finished?

When an object has an end date, an `ObjectEnd` comes out. Remove its copies by machine key, object key **and**
contract, since some machines use object key 1 on every contract:

```csharp
List<ObjectEnd> finished = [.. ends.DistinctBy(end => (end.MachineKey, end.ObjectKey, end.OperationalContractNumber))];
```

No `ObjectEnd` means only that no document read so far has an end date. A contract with several objects or machines is
finished when each of them is. The name is ours: StanForD has only the object's `EndDate`.

StanForD also has an end date per delivery at a landing (`ForwardEndDate`). It is **not read**: in the samples more
loads came after 375 of its 387 dates.

### How far was driven?

`DistanceFromLastUnloading` is the trip's, in metres, and is on every partial load of the trip. Count it once per
machine and load key:

```csharp
int? metres = partialLoads
    .DistinctBy(p => (p.MachineKey, p.LoadKey))
    .Sum(trip => trip.DistanceFromLastUnloading);
```

In the samples that gives 197 km, where a sum over every partial load gives 220 km. Only 135 of the 242 trips have a
distance.

## How much is filled in

StanForD makes much of this optional. Counted on the masked samples: 217 documents of **six contracts**, each with one
machine and one landing, 371 partial loads without copies. That is too few to say how the industry works; it shows what
can happen.

| Needed to fetch the wood | Of 6 landings | Of 371 partial loads |
|---|---|---|
| Contract (`OperationalContractNumber`) | 6 | 371 |
| What it is (`DeliveryInfo`) | 6 | 371 |
| Volume (`VolumeUnderBark`) | 6 | 371, 18 of them 0 |
| Where it is going (`DeliveryDestination`) | 6, at least partly | 332 |
| Coordinates (`LocationLatitude`, `LocationLongitude`) | 5, one not in every document | 316 |
| Landing's number or name (`LocationInfo`, `LocationName`) | 4 | 216 |
| Delivery in plain words (`DeliveryName`) | 2 | 146 |
| Weight (`GreenMassUnloading`) | 1 | 40 |
| **Road condition (`RoadCondition`)** | **0** | **0** |

**A missing road condition says nothing about the road.** It does not mean that the road is passable. One landing has
`----`, which is kept as written.

**Volumes are estimates.** `DeliveryEstimationMethod` says how each was found: for 216 partial loads by the operator's
eye, also for those that were weighed, and for 155 from the harvester's documents. All 106 partial loads with a volume
both under and over bark have the same number in both, so one of them is not a real volume.

## Reading StanForD where it says little

StanForD's schema describes every element, but not always how it is used. `DeliveryInfo` is an example of how to work
with that, and other elements need the same care.

**What StanForD says**: free text, normally used by the logging organisation, with no constraints on how.

**How it is used in Sweden**: it normally holds the **assortment code**, the goods that are traded, such as `104-1`. A
harvester's document has the same code in `ProductInfo`. This is documented, but not in the schema, and partly only in
Swedish. We guessed it from the samples first, and found the documents afterwards:

| Step | Guess | Evidence in the samples | What the documents say |
|---|---|---|---|
| 1 | The text holds a code | All 75,317 logs with a classified product have one | "Today normally assortment code" [1, appendix 3] |
| 2 | Harvester and forwarder write the same code | 366 of 371 partial loads, in the original documents | The same comment on both fields [1, appendix 3] |
| 3 | The first two digits are the kind of wood | Product names fit | 01 sawlogs, 10 pulpwood, 28 small sawlogs, 43 stem parts, 50 fuelwood [3, pp. 11-12] |
| 4 | The third digit is the species | It fits the species of 75,124 of the 75,317 logs | 0 conifers, 1 pine, 2 spruce, 3 broadleaved, 4 birch, 5 aspen, 9 mixed [4, p. 74]. It means something else where species does not matter [3, p. 13] |
| 5 | The rest is a variant, or a receiver when it is letters | A few product names resemble the letters | `012-2` is thinner and `012-3` coarser spruce sawlogs than `012-1` [2, p. 7]; letters stand for a place, industry or company [2, p. 8] |

So `104-1` is birch pulpwood: `10` pulpwood, `4` birch, `-1` the first variant.

**It is a habit, not a rule.** The codes have kept an old form, but have no built-in logic today and need not be four
characters long [2, p. 3]. A code made tomorrow may not follow it.

Sources, by title, since they move:

1. Skogforsk and Metsäteho, *Introduction to StanForD 2010* (draft, 2020-08-20)
2. *Sortimentsstrukturen i VIOL 3* (version 1.0, 2021-09-10)
3. *VIOL Koder* (version 11.2, 2025-02-06)
4. The official list of papiNet codes (version 56.0)

What this package does with it:

- **`DeliveryInfo` is carried as written**, under StanForD's name. No member is called assortment or species.
- **Reading meaning into free text is left to the client.** A wrong reading then costs a query, not the data. Optional
  policies for how an industry uses StanForD may come later.
- **The codes in the masked samples are masked too**, so they do not say what the wood is, and do not match the
  harvesters' codes.

### Which species is it?

A partial load does not say. A delivery is one kind of goods, which can hold several products and species: conifer
pulpwood is both pine and spruce. 265 of 371 partial loads name no products, and none gives their shares.

Harvesting's logs give an estimate, since each has its species. Where a contract cut 239 m³ of spruce and 121 m³ of pine
with the same code, what lies at the landing with that code is probably two thirds spruce.

## What we don't know

Little is published about how forwarding is done in practice. Until a question is answered, the package carries what
the document says, leaves empty what it does not, and interprets nothing.

| # | Question | What the package does |
|---|---|---|
| U1 | Who fills in road condition, and with which codes? StanForD has none. It may be meant for the Swedish ones: a road standard of four digits, and codes for reloading, snow ploughing and strip road [3, pp. 28-29] | Carries it as written |
| U2 | When it is missing, does the transporter get it some other way? | Nothing |
| U3 | Is one delivery at one landing one pile? | Never calls it a pile |
| U4 | Who decides what a delivery contains: the office or the operator? | Carries the delivery as written |
| U5 | Is the assortment code always in `DeliveryInfo`, also outside Sweden? | Documents it as Swedish use |
| U6 | Is the object's end date really the end, also when a forwarder returns? | Carries the date as written |
| U7 | How exact is the volume when a truck comes? | Carries the method, corrects nothing |
| U8 | Do transporters want volume or weight? | Carries both |
| U9 | Why do some machines start delivery keys again in every document? | Groups by what the delivery says |
| U10 | Does the seller's measurement receipt show the assortment code? | Nothing depends on it |

**Do you drive, plan or measure this wood, or write these documents? Please tell us** in an
[issue](https://github.com/ForestryAI/forestry-sdk-for-net/issues/new), naming the question. An answer for one country
or one machine is useful too. Please don't attach a real document: it can hold personal data.

## Identification

A metric has the members that identify it, never combined into one. Which of them do is an interpretation, chosen where
metrics are written, not here:

| Interpretation | `PartialLoad` | `ObjectEnd` |
|---|---|---|
| Forestry AI | `OperationalContractNumber`, `MachineUserID`, `LoadKey`, `PartialLoadKey` | `OperationalContractNumber`, `MachineUserID`, `ObjectKey`, `EndDate` |
| StanForD | `MachineKey`, `LoadKey`, `PartialLoadKey` | `MachineKey`, `ObjectKey`, which can repeat across contracts |

What StanForD's keys promise, and their limits, are in Forestry.StanForD's
[Identification](../Forestry.StanForD/README.md#identification).
[Forestry.ADX.StanForD](../../azure/Forestry.ADX.StanForD/README.md#identifications) uses an interpretation to leave out
what is stored already. `LoadKey` is a `long`, since some machines write 18 digits.

## Choices

```csharp
DeserializeXmlOptions options = new DeserializeXmlOptions()
    .AddForwarding(forwarding =>
    {
        forwarding.OperatorMissing = PolicyReaction.Warn;
        forwarding.Unmatched = UnmatchedOccurrence.Ignore;
    });
```

`PolicyReaction` and `UnmatchedOccurrence` are in namespace `Forestry.StanForD`.

| Setting | Default | What it is about |
|---|---|---|
| `OperatorMissing` | Fail | A load without an operator, which StanForD requires. Let through, `OperatorKey` is 0 |
| `LoadNumberMissing` | Fail | A load without a number, which StanForD requires. Let through, `LoadNumber` is 0 |
| `MachineUserIDMissing` | Fail | A machine without a user id, which StanForD requires. Let through, it is empty |
| `ContractNumberMissing` | Warn | An object without a contract number, optional in StanForD but needed in Sweden |
| `MachineKeyNotGuid` | Ignore | A machine key in another form than StanForD asks for. Used as written |
| `Unmatched` | Fail | A category of volume, weight or number of items that no member takes |

Whatever the settings, reading throws an `InvalidDataException` naming what is missing when a machine key, load key,
partial load key, unloading time or creation date is missing, or a landing, object, delivery or operator is not defined
before it is used.

A warning is an event of the `Forestry-StanForD` event source; Harvesting's README shows
[how to listen](../Forestry.StanForD.Harvesting/README.md#choices).

## Writing JSON Lines

`AddForwarding()` also sets up the options of any format to write. A missing number is written as `null`:

```csharp
SerializeJsonLinesOptions writing = new SerializeJsonLinesOptions().AddForwarding();

using FileStream output = File.Create("partial-loads.jsonl");

foreach (PartialLoad partialLoad in partialLoads)
{
    TelemetrySerialization.Serialize(partialLoad, output, writing);
}
```

It needs [Forestry.Serialization.JsonLines](../../serialization/Forestry.Serialization.JsonLines/README.md).

## Good to know

- **Times are UTC.** Two of the six contracts write `+00:00` in January and February, where StanForD asks for local time
  with its offset. If it was local time, those are an hour late; the documents do not say.
- **An unloading time can be later than the document's creation time**, usually by less than half a minute.
- **`ObjectEnd.StartDate` may be the document's creation time**, as on two of the six contracts. For how long forwarding
  took, use the first unloading.
- **A document's end comes out before its partial loads**, so keep reading after it.
- **A document with many definitions** (deliveries, landings, operators) can reach the deserializer's limit of 100 kept
  telemetries. It then fails, naming the setting to raise, `MaxContextTelemetries`. The most seen is 23. Loads are not
  kept, so their number does not matter.

## How often forwarders send documents

How often a forwarder sends a document is not information in circulation in the forestry industry, yet it decides how an
ingestion pipeline is built. Measured on the masked samples by creation time, per scope (a contract and a machine); how
it is measured, and its limits, are in the
[samples README](../../../samples/stanford/README.md#how-often-machines-send-documents).

<!-- transfers:forwarding -->
Forwarding (`fpr`): 217 documents of 6 contracts, January to April 2026. A sample of the masked documents in this repository, not an industry average. To measure again: `dotnet run --project samples/stanford/transfers/src -- --update`.

| Measure | Value |
|---|---|
| Documents | 217 |
| Scopes (contract × machine) | 6 |
| Contracts with more than one machine | 0 |
| Time between a scope's documents, median | 49 min |
| 25th / 75th / 90th percentile | 9 min / 1.7 h / 8.3 h |
| Under 1 minute / under 5 minutes | 52 / 52 of 211 |
| Each scope's median | 0 min to 6.0 h |
| Sent 06-12 / 12-18 / 18-06 (the machine's time) | 35% / 45% / 19% |
<!-- /transfers -->

## What it will not do

- **No removal of copies**; see "Remove copies before adding anything up".
- **No client, resource or output format.** Those belong to the clients that use this package.
- **No other messages**, and nothing about what trucks have fetched.
- **No extensions.** `Extension` elements hold whatever the program that wrote them wants; they are not read.

## Tests

```bash
dotnet test sdk/stanford/Forestry.StanForD.Forwarding/Forestry.StanForD.Forwarding.slnx
```

They read small handwritten documents and the masked samples. With `STANFORD_FPR_FOLDER` naming a local folder of real
documents they read that folder instead of the samples; real documents hold personal data and are never committed.
