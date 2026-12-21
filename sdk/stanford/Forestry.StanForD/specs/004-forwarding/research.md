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
| R43 | Four types move from Harvesting to Forestry.StanForD | Agreed by the developer, 2026-12-17 |
| R44 | One set of options per message | |
| R45 | Landings and deliveries are kept in memory, loads are not | |
| R46 | Volume by category, one member each | |
| R47 | Identification as in Harvesting, by StanForD's keys | Agreed by the developer, 2026-12-18 |
| R48 | Masking keeps codes the harvester used | Agreed by the developer, 2026-12-17. Still needs the original documents, and a review |
| R49 | CI, sample, READMEs | |
| R50 | Units come from the document's root element | |
| R51 | StanForD's texts are carried as text, not as enums | |
| R52 | `ObjectEnd`'s `Id` can repeat across contracts: keep it, and say so | Agreed by the developer, 2026-12-18 |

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
- **Tried**: 5 ends from 5 documents, each with its contract and, with `StartDate` added in a copy of the package, its
  start date. A document with an end date and no loads
  at all is not in the samples, so a test fragment must cover it.
- **Checked**: `EndDate` exists in one place in the schema, and everything copied is written before it.
- **A harvester's document** can have an end date too. An `EndDate` with no Forwarding header before it is therefore
  not an `ObjectEnd`. Tried with a harvester's document given an end date: nothing comes out. A Forwarding header
  without a creation date fails (FR-013).
- **The name is ours**: StanForD has no "object end", only the optional `EndDate`, "mandatory when object is finished".
  The doc comment says so. The developer agreed to keep the metric and its name, 2026-12-18.
- **Why not a member of `PartialLoad`**: the end date comes in the last document, after most partial loads are stored
  without it. Their later copies are removed, and the date with them.
- **Adds**: `StartDate` to Forestry.StanForD's `ObjectDefinition`, nullable (R42).
- **The start date is not always one**: on 2 of 6 contracts every document gives its own creation time as the object's
  start date, so an end there equals its start to the second. It is carried as written, and the README says to take
  the first unloading time for how long forwarding took.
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
  empty string, as in Harvesting. An empty element is read as `null`, so Forwarding makes it an empty text when copying it.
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
- **Tried**: the move made in a copy of the repository. Harvesting's tests pass unchanged, except the three in both
  packages that list which public types each holds, which must list the new ones.
- **The policies stay apart**: a stem's latitude and a landing's go to different members, so each package has its own
  policy for the shared type.
- **Why now**: after 1.0.0 the same move is a breaking major version.
- **Alternatives**: copies in Forwarding, rejected: whoever uses both packages gets two `CoordinateReferenceSystem`,
  and every use of the name becomes ambiguous. Forwarding referencing Harvesting, rejected by constitution A1.
- **Stays in Harvesting**: everything about stems and logs, and its header. The small helper classes for setting a
  member by category name `Stem` and `Log` in their messages, so Forwarding has its own, unless the plan finds one
  worth sharing.

## R44 - One set of options per message

- **Decision**: `AddForwarding` on `DeserializeXmlOptions`, shaped as `AddHarvesting`, with `ForwardingOptions`:
  `Unmatched` (fail), `MachineKeyNotGuid` (ignore), `ContractNumberMissing` (warn), `OperatorMissing`, `LoadNumberMissing` and
  `MachineUserIDMissing` (fail, since StanForD requires them; added 2026-12-18), `MetricIdentification`. One options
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
- **What StanForD says** (schema V4p1): a `LoadKey` "must be totally unique for a certain MachineKey", and a
  `PartialLoadKey` is unique inside its load. The object's key is therefore not needed.
- **Industry practice** adds the object key: machine, object, load and partial load. The object is found through the
  landing.
- **Tried on the samples**, which hold 371 distinct partial loads:

  | Keys | Distinct |
  |---|---|
  | Machine, load, partial load | 371 |
  | Machine, object, load, partial load | 371 |
  | Machine, contract, landing, delivery, partial load | 176 |

  Without the load key 195 partial loads would be lost as copies, since four of the six machines
  start `PartialLoadKey` again in every load. The other two number on.
- **Not in the `Id`**: the landing's key adds nothing. The delivery's key could give one partial load two `Id`s, since a
  changed delivery gets a new key.
- **For the later Forestry.ADX.StanForD spec**, agreed the same day:

  | Identification | Partial load `Id` |
  |---|---|
  | `stanford` | `{MachineKey}_{LoadKey}_{PartialLoadKey}` |
  | `papinet` | `{MachineKey}_{ObjectKey}_{LoadKey}_{PartialLoadKey}` |
  | `forestry-ai` | Contract, load key and partial load key, with a machine. Stems use `MachineUserID`, which all six forwarders have too, so it can be the same |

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

- **CI**: `ci.yml` gets the package in its build and pack lists, `release.yml` in its package choice and its folders.
  Its third list, of packages allowed on nuget.org, changes in a pull request of its own when the package is ready to
  be public (FR-023).
- **Sample**: `samples/stanford/forwarding/`, as the Harvesting sample, in the same solution. It removes copies by `Id`
  in memory, which is fine for 371 partial loads and is said to be no way to do it for real.
- **Tests on real documents**: `STANFORD_FPR_FOLDER` names a folder of one's own, as `STANFORD_HPR_FOLDER` does.
- **README**: the table of how often forwarders send documents is generated between markers in Forestry.StanForD's
  README and in the samples' README. The first moves to the new package's README (FR-019), and the test that keeps it
  current must follow.

## R50 - Units come from the document's root element

- **Decision**: the root element `ForwardedProduction` is read as a telemetry that never comes out, for its
  `volumeUnit` and `weightUnit`. Every partial load copies both.
- **Tried**: all 371 partial loads get `m3` and `kg`.
- **Found on the way**: Harvesting's `Log` has `DiameterUnit`, `LengthUnit` and `VolumeUnit`, but nothing sets them.
  They are empty on every log of the sample run, and so in 1.0.0-rc.1. A bug of its own, to be fixed apart from this
  spec, in the same way.
- **Distance has no unit attribute**: the schema says metres.

## R51 - StanForD's texts are carried as text

- **Decision**: the estimation method and unit, the density's category and all free text are `string`, as written. Only
  the coordinate reference system is an enum, as in Harvesting.
- **Why**: they are only grouped by and shown, never decide which member a value goes to, so an unknown text does no
  harm. As enums, a text from another version would fail the whole document.
- **FR-014 is about the others**: categories of volume, weight and number of items, and north or south, decide a member
  or a sign. An unknown one fails or is ignored, as configured.

## R52 - An `ObjectEnd`'s `Id` can repeat across contracts

- **The problem**: two of the six machines give the object key 1 in every document. If such a machine starts on another
  contract and again says 1, both ends get the `Id` `{MachineKey}_1`. Removing copies by `Id` then loses one of them,
  and "is it finished?" is wrong for that contract. The samples cannot show it: each machine is on one contract.
- **Partial loads are safe there**: the same two machines use load keys of 18 digits that begin with the unloading
  time (`20260126 0841...`, all 46), so they do not start again.
- **Decision**: keep StanForD's keys as the `Id` (FR-002, constitution C1), and say in the documentation and README that
  copies of `ObjectEnd` are removed by `Id` **and contract number**. The sample does so.
- **Alternatives**: putting the contract in the `Id`, rejected: constitution C1 lets the StanForD packages ship only
  StanForD's keys; another identification can be set by configuration. Leaving it unsaid, rejected by S0.
- **The same holds for landings**: their key is 1 on four contracts, so a landing is told apart by contract, object and
  key.

## R53 - An empty element is a missing one, in Harvesting too

- **The problem**: the reader gives `null` for an empty text and 0 for an empty number, on purpose. Harvesting 1.0.0-rc.1
  copies them as they are. A text that promises to be empty is then `null`, and an empty stem or log key ends up as 0 in
  the `Id`. A log without any key does too, as does a stem without a key and without logs.
- **Counted** on the 246 masked documents: 241,012 of 246,544 logs and 76,019 of 90,374 stems have a `null` text, mostly
  `MachineOwnerID`. No stem key, log key or creation date is empty or missing.
- **Decision**: an empty text comes out empty. An empty or missing stem key, log key or creation date fails, naming it.
  No setting: without them there is no `Id` or time.
- **What changes for a reader**: those `null`s become `""` in JSON Lines. No `Id` or other value changes.
- **Left as it is**: a missing or empty measurement is still 0 in Harvesting (R42).

## What research did not answer

None of these stops the plan; the rule for each is in the spec's "What we don't know".

- Who fills in road condition, and with which codes (U1, U2). VIOL Koder (version 11.2, p. 28) has a road standard of
  four digits that the element is probably meant to hold, and lists of their own for reloading, snow ploughing and strip
  road (p. 29). Checked 2026-12-21: the codes are Swedish industry practice, not StanForD's. The schema says "non
  standardised codes (free text)", and the introduction names the element without any codes. No sample has a digit in it,
  so there is nothing to test a reading on, and the package does not decode it.
- Why 4 of 6 machines start delivery keys again at 1 in every document, although a key should be unique for the machine
  (U9). It does not touch the reader, which uses the key only within a document, nor any `Id`, which has no delivery
  key in it.
- Whether an object's end date survives a forwarder coming back (U6): no sample shows it.
- Whether the seller's measurement receipt shows the assortment code (U10). That wood is sent and measured by it is
  documented (spec, "From stump to receipt").
- How documents from other countries or control systems look: the samples are six contracts.
