# Research: Forestry.StanForD.Forwarding, what lies at which landing

Decisions for [spec 004](spec.md), numbered on from spec 003's R23-R38. Each: decision, why, alternatives. **Tried**
means run on 2026-12-17 in a throwaway program outside the repository, which read all 217 masked Forwarding documents
with the code of this branch unchanged. Every decision is a proposal until the developer confirms it (constitution
C7).

| # | Decision | Needs from the developer |
|---|---|---|
| R39 | A package of its own, its spec in the Forestry.StanForD silo | |
| R40 | `ObjectEnd` is read from the `EndDate` element | |
| R41 | `LoadKey` and `LoadNumber` are `long`; `Identification.Create` gets an overload | |
| R42 | Missing is `null`, shown by nullable members | |
| R43 | Four types move from Harvesting to Forestry.StanForD | **Yes: breaks source for rc.1 users** |
| R44 | One set of options per message | |
| R45 | Landings and deliveries are kept in memory, loads are not | |
| R46 | Volume by category, one member each | |
| R47 | Identification as in Harvesting | |
| R48 | Masking keeps codes the harvester used | **Yes: the original documents, and a review** |
| R49 | CI, sample, READMEs | |

## The layer underneath

A partial load in the document says very little: three keys and a volume. Everything a transporter needs is somewhere
else in the same document, and the keys lead there. Reading Forwarding is mostly following them.

```text
Forwarding document                        kept while reading          metric (comes out)
───────────────────                        ──────────────────          ──────────────────
<ForwardedProductionHeader>
  <CreationDate>                        ─▶ header ───────────────────┐
<Machine>                               ─▶ machine ──────────────────┤
  <OperatorDefinition>   OperatorKey    ─▶ operator ─────────────┐   │
  <ObjectDefinition>     ObjectKey      ─▶ object ◀──────────┐   │   │
    <EndDate>            (when finished) ────────────────────│───│───│──▶ ObjectEnd
  <LocationDefinition>   LocationKey    ─▶ landing ──ObjectKey   │   │
  <DeliveryDefinition>   DeliveryKey    ─▶ delivery ─────┐   │   │   │
  <Load>                                                 │   │   │   │
    LoadKey, time, distance, OperatorKey ────────────────│───│───┤   │
    <PartialLoad>                                        │   │   │   │
      LocationKey, DeliveryKey, <LoadVolume> ────────────┴───┴───┴───┴──▶ PartialLoad
```

This works while reading forward once, because StanForD writes every definition before the first load, and a load's own
values before its partial loads. **Checked**: true of the V4p1 schema and of all 217 documents.

### One trip, followed by hand

One load from a masked document (`03690497`, 2026-04-13 17:58): one trip that unloaded two deliveries at one landing.

| Where it is in the document | First partial load | Second partial load |
|---|---|---|
| `Load`: key 53793, trip number 8 | `LoadKey` 53793, `LoadNumber` 8 | the same |
| `Load`: 2,575 m since the last unloading | `DistanceFromLastUnloading` 2575 | **the same 2,575 m, not 2,575 more** |
| `Load`: unloaded 17:58:34+02:00 | `UnloadingTime` 15:58:34 UTC | the same |
| `PartialLoad`: its key | 54308 | 54309 |
| `PartialLoad`: volume under bark | 1 m³ | 14 m³ |
| `DeliveryKey` 2204 and 2226, then `DeliveryDefinition` | `DeliveryInfo` `020-XQD`, to "Destination 14" | `769-5`, to "Destination 15" |
| `LocationKey` 17120, then `LocationDefinition` | "Location 2", number 1, coordinates | the same |
| the landing's `RoadCondition` | `----`, as written | the same |
| the landing's `ObjectKey` 17083, then `ObjectDefinition` | contract `03690497` | the same |
| Put together | `Id` `74B0DEFF-…_53793_54308` | `Id` `74B0DEFF-…_53793_54309` |

It shows four things in one trip: volume adds up (15 m³), distance does not, the contract is three steps away
(partial load, landing, object), and a road condition can be filled in and still say nothing. The two codes are masked,
which is why they are no real assortment codes (R48).

## R39 - A package of its own, its spec here

- **Decision**: the code is the package `Forestry.StanForD.Forwarding` in `sdk/stanford/Forestry.StanForD.Forwarding/`,
  with the same layout as Forestry.StanForD.Harvesting. Its spec, this research and the plan stay in the
  Forestry.StanForD silo, which governs all three packages (constitution 3.1.0).
- **Why**: who reads only harvesters' documents should not get Forwarding's types, and the reverse (as R23).
- **Alternatives**: a silo of its own, rejected: the same constitution would be kept twice.

## R40 - `ObjectEnd` is read from the `EndDate` element

- **The problem**: one XML element becomes one telemetry. The end date is inside `ObjectDefinition`, which already
  becomes the object that partial loads are described with, so that element cannot also become an `ObjectEnd`.
- **Decision**: let the `EndDate` element itself be the `ObjectEnd`. Its text is the end date, and its policy copies
  the key, contract, name and start date from the `ObjectDefinition` around it.

  ```xml
  <ObjectDefinition>
    <ContractNumber>03690497</ContractNumber>
    <ObjectKey>17083</ObjectKey>
    <StartDate>2026-04-13T06:16:37+02:00</StartDate>
    <EndDate>…</EndDate>          ← becomes one ObjectEnd; no element, no ObjectEnd
  </ObjectDefinition>
  ```

- **Why**: "an end date or none" (P4) then needs no code at all: without the element nothing comes out. The
  deserializer already lets a class name its element (`[XmlElementName("EndDate")]`), so nothing in
  Forestry.Serialization changes.
- **Tried**: 5 ends from 5 documents, each with its contract and start date. A document with an end date and no loads
  at all is not in the samples, so a test fragment must cover it.
- **Checked**: `EndDate` exists in one place in the schema, and everything copied is written before it.
- **A harvester's document** can have an end date too. An `EndDate` with no Forwarding header before it is therefore
  not an `ObjectEnd`. Tried with a harvester's document given an end date: nothing comes out. A Forwarding header
  without a creation date fails (FR-013).
- **Adds**: `StartDate` to Forestry.StanForD's `ObjectDefinition`.
- **Alternatives**: letting a policy create extra telemetries, rejected: a change to the deserializer for one metric.
  An end date on every partial load, rejected in the spec (FR-010).

## R41 - Long load keys

- **Decision**: `LoadKey` and `LoadNumber` are `long`. `Identification.Create` gets a second overload taking `long`
  keys beside the one taking `int`.
- **Why**: 46 of 242 trips have an 18-digit key. An `int` holds 10 digits at most, a `long` always holds 18.
- **Tried**: the compiler picks the `int` overload for Harvesting's calls and the `long` one as soon as one key is
  `long`, so no call in Harvesting changes and its `Id`s stay the same (SC-006).
- **`PartialLoadKey`, `LocationKey`, `DeliveryKey` and `ObjectKey` stay `int`**, as Harvesting's keys. All fit in the
  samples, and a key that does not fit fails, never wraps.
- **Alternatives**: changing the one method to `long`, rejected: it changes a published method, and `int` keys would no
  longer fit as they are. `ulong`, StanForD's own type, rejected as in R25: Kusto's `long` is signed. Text, rejected:
  one load key would then sort and compare unlike all other keys.

## R42 - Missing is `null`

- **Decision**: optional numbers, coordinates and distances are nullable (`decimal?`, `int?`). Missing text stays an
  empty string, as in Harvesting.
- **Tried**: the reader, the policies and JSON Lines all support it today. A partial load with one volume is written as
  `"VolumeSob":null,…,"VolumeSub":25`. In the samples 265 partial loads lack a volume over bark and 18 have a volume
  under bark of 0: the two are told apart.
- **In queries**: Kusto's `sum` and `avg` skip nulls, so a missing volume does not pull an average down, as a 0 would.
- **Harvesting keeps its 0s**. Changing it would change published columns; a decision of its own if wanted.

## R43 - What moves to Forestry.StanForD

- **Decision**: four public types move from Forestry.StanForD.Harvesting to Forestry.StanForD, since both messages need
  them: `Latitude`, `Longitude`, `CoordinateReferenceSystem` and `UnmatchedOccurrence` (fail or ignore an unknown
  category). The rule that south and west are negative moves with them, so a landing and a stem get their sign from one
  place.
- **What it costs**: both packages are out as 1.0.0-rc.1. Code that names one of the four needs `using
  Forestry.StanForD;`, and a program built against rc.1 must be rebuilt. No column, value or `Id` changes. Both
  packages need a new release candidate; Forestry.ADX.StanForD does not use the four.
- **Why now**: after 1.0.0 the same move is a breaking major version.
- **Alternatives**: copies in Forwarding, rejected: whoever uses both packages gets two `CoordinateReferenceSystem`,
  and every use of the name becomes ambiguous. Forwarding referencing Harvesting, rejected by constitution A1.
- **Stays in Harvesting**: everything about stems and logs, and its header. The small helper classes for setting a
  member by category name `Stem` and `Log` in their messages, so Forwarding has its own, unless the plan finds one
  worth sharing.

## R44 - One set of options per message

- **Decision**: `AddForwarding` on `DeserializeXmlOptions`, shaped as `AddHarvesting`, with `ForwardingOptions`:
  `Unmatched` (fail), `MachineKeyNotGuid` (ignore), `ContractNumberMissing` (warn), `MetricIdentification`. One options
  object reads one kind of message.
- **Tried**: calling both on one options object does not work: the shared definitions would be registered twice, and
  reading fails with a message about `Enumerate` that says nothing about the cause.
- **So**: the second call MUST fail at once, saying to use one options object per message, and the README says the
  same. Writing is different: one `SerializeOptions` may take both messages' metrics.
- **The wrong document**: a harvester's document read as Forwarding gives nothing, and the reverse. Tried both ways.
- **Alternatives**: making both calls work together, rejected for now: nobody has asked, and the file name's extension
  (`hpr`, `fpr`) already tells a client which it has.

## R45 - What is kept in memory

- **Decision**: the header, machine, operators, objects, landings and deliveries are kept until the document ends; a
  load only while it is being read (constitution C5).
- **Tried**: a document with 100 times as many loads (88 KB to 6.9 MB, 10,601 metrics) used no more live memory.
- **Limit**: the number of deliveries grows slowly during a contract; a document in the samples has at most 23
  definitions, and the deserializer keeps at most 100 telemetries by default. A document with more fails, naming the
  setting to raise (`MaxContextTelemetries`). The README says so, since a forwarder with many deliveries may get there.

## R46 - Volume, weight and number of items

- **Decision**: one member per category, set by the attribute the document writes, as `Log`'s volumes are. Names are
  for the data model.

  | Category in the document | Seen in, of 371 |
  |---|---|
  | `Volume, m3sub` (solid, under bark) | 371 |
  | `Volume, m3sob` (solid, over bark) | 106 |
  | `Solid volume of bundles (length*cross sectional area), m3` | 106 |
  | `Loose volume, m3` | 0 |
  | `Solid volume including bark, branches and needles, m3` | 0 |
  | Weight, `Unloading` | 40 |
  | Weight, `Loading` | 0 |

- **Why also the unseen ones**: the schema allows them, and an unknown category fails the document (FR-014).
- **The same category twice** in one partial load fails, as in Harvesting: there is no telling which is right.
- **Where the volume came from**: `DeliveryEstimation` has a method and a unit, both carried. In the trip above it says
  "Manual estimation by operator", in m³ over bark. The three equal numbers are then probably one estimate written
  three times. That is a guess, so the README says it and the package does not act on it.
- **`Density`** has an attribute saying over or under bark in older documents and an element for it in the newest
  version. It is carried as written; the data model decides the name.

## R47 - Identification

- **Decision**: a `MetricIdentification` class for Forwarding with `PartialLoadId` and `ObjectEndId`, StanForD's keys
  by default and replaceable, as Harvesting's. Its policies are registered last, so a replacement sees every member.
- **Why not one class for both messages**: it would have to know stems and partial loads, which belong to different
  packages (A1).
- **Copies**: 5,755 partial loads were read and 371 were left after removing copies by `Id`, with no differences in
  volume between copies.

## R48 - Masking keeps the codes the harvester used

- **Today**: `ProductInfo` is kept as written, `DeliveryInfo` gets a random code of the same shape. So a masked
  document says `769-5` where the harvester's says something else, and cut and forwarded volume cannot be compared.
- **Decision**: a new rule for `DeliveryInfo`: when a harvester's document of the same contract has the code as
  `ProductInfo`, keep it; otherwise mask it as today. The masker already goes through all documents once before writing
  any, harvesting first, so the codes are known when they are needed.
- **Why it is safe**: a kept code is already public in the same contract's harvesting samples. Nothing new is shown
  except which delivery had it.
- **Result to expect**: 366 of 371 partial loads get a code that matches; 5 stay masked.
- **Needs the developer**: the original documents and their mapping are outside the repository. All Forwarding samples
  are written again, and only `DeliveryInfo` may differ from today's: the check is a comparison with everything else
  equal. The developer reviews them before they are committed (constitution S1).
- **Order**: last, on its own. Everything else can be built and tested on today's samples.

## R49 - CI, sample and READMEs

- **CI**: `ci.yml` gets the package in its build and pack lists, `release.yml` in its three lists. Releasing it is for
  later (FR-023).
- **Sample**: `samples/stanford/forwarding/`, as the Harvesting sample, in the same solution. It removes copies by `Id`
  in memory, which is fine for 371 partial loads and is said to be no way to do it for real.
- **Tests on real documents**: `STANFORD_FPR_FOLDER` names a folder of one's own, as `STANFORD_HPR_FOLDER` does.
- **README**: the table of how often forwarders send documents is generated between markers in Forestry.StanForD's
  README and in the samples' README. The first moves to the new package's README (FR-019), and the test that keeps it
  current must follow.

## What research did not answer

None of these stops the plan; the rule for each is in the spec's "What we don't know".

- Who fills in road condition, and with which codes (U1, U2). VIOL Koder (version 11.2, p. 28) has a road standard of
  four digits that the element is probably meant to hold. No sample has a digit in it, so there is nothing to test a
  reading on, and the package does not decode it.
- Why 4 of 6 machines start delivery keys again at 1 in every document, although a key should be unique for the machine
  (U9). It does not touch the reader, which uses the key only within a document, nor any `Id`, which has no delivery
  key in it.
- Whether an object's end date survives a forwarder coming back (U6): no sample shows it.
- Whether the seller's measurement receipt shows the assortment code (U10). That wood is sent and measured by it is
  documented (spec, "From stump to receipt").
- How documents from other countries or control systems look: the samples are six contracts.
