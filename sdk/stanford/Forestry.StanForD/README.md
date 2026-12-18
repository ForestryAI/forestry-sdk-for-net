# Forestry StanForD

This library holds what [StanForD](https://www.skogforsk.se/)'s production messages share, for flattening their
documents into telemetries for big data analysis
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

Each message has a package of its own, built on this one. The first is
[Forestry.StanForD.Harvesting](../Forestry.StanForD.Harvesting/README.md), for Harvesting documents (`hpr`):
**to flatten a Harvesting document into stems and logs, start there.**

## Install

```bash
dotnet add package Forestry.StanForD --prerelease
```

From [nuget.org](https://www.nuget.org/packages/Forestry.StanForD); `--prerelease` while the version is a release candidate.

## What it holds

What a document measures depends on its message (a Harvesting document stems and logs, a Forwarding document
loads), but every production message is read against the same machine and common definitions. Those stay
here, in namespace `Forestry.StanForD`:

- **`Dimensions`**: the `Machine` and the object, species group, operator and product definitions, read so
  their names and identifiers can be copied onto a message's metrics. They never come out themselves. They
  extend `Telemetry` for a mechanical reason: deserialization materialises only telemetries, so a context-only
  entity is one too. What a message measures, and writes out, extends `Metric`.
- **`Parts`**: the telemetries that carry a definition's values one level down (`SubObject`,
  `ContactInformation`, `ClassifiedProductDefinition`, `ProductDestination`, `LoggingContractor`), whose
  policies copy them onto their definition or the machine.
- **`Policies`**: keeping the machine and the definitions in the deserialization context, failing a definition
  without its key, and the two settings below: a machine key that is not a GUID, and an object without a contract
  number.
- **Tools for message packages**:
  - `AddStanForD()` registers the shared telemetries and their policies; a message package's own options call
    it first (`AddHarvesting()` does). One options object reads one message: a second call on the same options
    throws.
  - `Metric`, the base of what a message measures, with its required `Id`.
  - `Identification.Create` builds an `Id` from a machine reference and keys, `int` or `long` (see "Identification").
  - `StanForDContext` finds the machine, its key or user id, an object or a definition in the deserialization
    context for a metric, failing with an `InvalidDataException` that names what is missing.
  - `StanForDOptions`, given to `AddStanForD()`: `MachineKeyNotGuid` (fail by default) and `ContractNumberMissing`
    (warn by default), each a `PolicyReaction` (`Fail`, `Warn`, `Ignore`). A warning is an event of the event
    source `Forestry-StanForD`.
  - `[StanForDCategory]` names the StanForD element and attribute values a member takes, and
    `StanForDCategoryAttribute.Members<T>()` reads them for a policy.
  - `Latitude` and `Longitude`, whose `TryGetSigned` gives a coordinate its sign, and `CoordinateReferenceSystem`.
  - `UnmatchedOccurrence`: whether a category matching no member fails or is ignored.
  - `StanForDEnumConverter<TEnum>` reads and writes StanForD texts with spaces (e.g. "Other manual").

## Identification

**Every metric carries an identification: an `Id` combining user ids and keys that make it unique, and, where keys
can start again, a fingerprint guarding it.** Which user ids, keys and fingerprint is an interpretation's choice, set
by configuration. **StanForD's is the default**: its machine's `MachineKey`, then the keys that make it unique within
the machine. A stem is `{MachineKey}_{StemKey}`, a log `{MachineKey}_{StemKey}_{LogKey}`, built by each message package
with `Identification.Create`. The same stem read from two documents gets the same `Id`, so a copy can be recognised and
counted once downstream.

The sources are Skogforsk's StanForD 2010 schemas (V4p1, in `schemas/`) and *Introduction to StanForD 2010:
structural descriptions and implementation recommendations* (Skogforsk and Metsäteho, a draft of 2020-08-20, page 7,
"Key"):

| Key | Set by | Unique within |
|---|---|---|
| `MachineKey` | the machine; a GUID, hard coded by the manufacturer, changed when the computer's memory units are replaced | every machine |
| `StemKey` | the machine, never reset | its `MachineKey` |
| `LogKey` | the machine, reset for each stem | its stem |

So machine × stem × log is always unique, **as far as machine keys are**. Skogforsk, asked in December 2026, expects
GUIDs and, as far as it knows, manufacturers implement them well; all did in its
[Virkesvärdestest 2025](https://www.skogforsk.se/kunskapsbanken/kunskapsartiklar/2026/virkesvardestest-2025-annu-hogre-precision-men-tecken-pa-avmattning/).
The masked samples, taken directly from the machines, show otherwise:

- **The key's form follows the control system, not the manufacturer.** Machines running one manufacturer's control
  systems write 18 digits; other manufacturers' write GUIDs. A key that is not a GUID is used as written; whether it
  fails, warns or is ignored is `StanForDOptions.MachineKeyNotGuid` (fail by default here, ignore in
  [Forestry.StanForD.Harvesting](../Forestry.StanForD.Harvesting/README.md)).
- **Nothing registers machine keys**, so two machines could share one; and a key hard coded by one manufacturer means
  nothing to another.
- **Keys are reused against StanForD**: after a machine's computer is wiped, the same `Id` can come back with another
  stem number or diameter. A **fingerprint**, values a copy always repeats, tells such stems apart; StanForD's
  identification has none.

A document without a `MachineKey`, or with an empty one, fails: its metrics cannot be identified.

**Why `_`**: it needs no encoding in URLs, blob paths, KQL, JSON, CSV or file names, and papiNet's use case 05 writes
a log id as `StemKey_LogKey`. The schema does not exclude `_` from a `MachineKey` (nor from user ids), yet it cannot
make two `Id`s equal: keys are digits, and each kind of metric has a fixed number of them, so the last parts of an
`Id` are always its keys.

**Why keys are `int`**: the schema types keys as `unsignedLong` (`LogKey` `positiveInteger`, unbounded) without
saying why. 2.1 billion stems is beyond a machine's lifetime, so the packages hold keys as `int`; a wider key fails
where it is read, naming the member (#197).

**Other interpretations are configured outside the StanForD packages.** A message package takes one as configuration,
such as Forestry.StanForD.Harvesting's `HarvestingOptions.MetricIdentification`, built from the metric's members alone;
the contract number, the machine user id and the definitions' keys are members of their own for that.
[Forestry.ADX.StanForD](../../azure/Forestry.ADX.StanForD/README.md#identifications) has papiNet's and Forestry AI's,
whose fingerprint is the stem number, `DBH` and the butt log's length. This follows the constitution's C1 (3.0.0).

## Where StanForD's documentation falls short

StanForD's schemas and its introduction leave some things unsaid. Each point, with what the packages do about it:

| StanForD | What the packages do |
|---|---|
| The operational contract number has no form or length; it is a string, and optional | Kept a string, used as written. A missing one warns by default (`StanForDOptions.ContractNumberMissing`); a consumer needing a form holds it to one, as [Forestry.ADX.StanForD](../../azure/Forestry.ADX.StanForD/README.md#contract-numbers) does to digits |
| The machine key must be a GUID, yet some control systems write other forms (some 18 digits) | Used as written, never reformatted. Whether another form fails, warns or is ignored is `StanForDOptions.MachineKeyNotGuid` |
| What is required shows only in the schema's structure (`minOccurs`), not in the descriptions | The packages fail on what they cannot do without (a machine key, a definition's key, the header's creation date), naming what is missing |
| The 2010 introduction, the only description of how keys relate, is a draft (2020-08-20) | Its rules are cited where used, and checked against the masked samples (Identification above) |
| Which keys are unique within what is spread over each key's description | Gathered in the table under Identification |
| Keys are typed `unsignedLong` (`LogKey` `positiveInteger`, unbounded) without saying why | Held as `int`: 2.1 billion stems is beyond a machine's lifetime. A wider key fails where it is read, naming the member (#197) |

## How often machines send documents

How often forwarders send documents, and how often harvesters send quality control, is not information in circulation
in the forestry industry. Measured on the masked samples by creation time, per scope (a contract and a machine), until
each message has a package of its own; how it is measured, and its limits, are in the
[samples README](../../../samples/stanford/README.md#how-often-machines-send-documents). Harvesting's table is in
[Forestry.StanForD.Harvesting](../Forestry.StanForD.Harvesting/README.md#how-often-harvesters-send-documents).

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

<!-- transfers:harvesting-quality -->
Harvesting quality (`hqc`): 52 documents of 8 contracts, January to April 2026. A sample of the masked documents in this repository, not an industry average. To measure again: `dotnet run --project samples/stanford/transfers/src -- --update`.

| Measure | Value |
|---|---|
| Documents | 52 |
| Scopes (contract × machine) | 8 |
| Contracts with more than one machine | 0 |
| Time between a scope's documents, median | 1.8 h |
| 25th / 75th / 90th percentile | 1 min / 23.6 h / 47.7 h |
| Under 1 minute / under 5 minutes | 13 / 15 of 44 |
| Each scope's median | 0 min to 26.5 h |
| Sent 06-12 / 12-18 / 18-06 (the machine's time) | 27% / 62% / 12% |
<!-- /transfers -->

## Scope

- **Harvesting (`hpr`) is the only message package so far.** Harvesting holds the most valuable metrics (the
  value of cut products, how much of a contract has been cut over time) and the widest range of questions.
  Forwarding, Quality and Production Instructions packages are out of scope for now.
- **The latest schema version only**, V4p1, for the POC; the document's version is not checked. The
  real documents tested against are version 3.5.
- **XML only.** StanForD's older, non-XML format is out of scope.
- **Production, not monitoring.** Work time, fuel and machine effectiveness are in StanForD's
  operational monitoring (MOM) documents; the commercial chain (agreements, production plans, actor
  perspectives) is papiNet's. Neither is read here.

## Status

Spec 001 ([#90](https://github.com/ForestryAI/forestry-sdk-for-net/issues/90)) is implemented: Stem
and Log telemetries with identification, the document's creation time, conditional mapping of measurements, dimensions and
stem metrics, tested against handwritten fragments and real Harvesting documents. Spec 002
([#155](https://github.com/ForestryAI/forestry-sdk-for-net/issues/155)) added the masked samples, which
changed identification (no machine key, no global identifier) and found the gaps in "Known problems". Serialization
spec 005 added writing them (StanForD enum texts) and the round trip to JSON Lines. It is a working
example, fragile in places: see #110 (element names shared by a telemetry type and a member, and telemetries matched
anywhere in the document) and #109 (operator measurements). Performance is a later specification.

StanForD spec 003 ([#188](https://github.com/ForestryAI/forestry-sdk-for-net/issues/188)) is under way: it moved
Harvesting into [Forestry.StanForD.Harvesting](../Forestry.StanForD.Harvesting/README.md), leaving here what the
production messages share, and rewrites identification as StanForD's keys.

`schemas/` holds Skogforsk's StanForD 2010 schemas at V4p1: every message (Harvesting's
`HarvestedProduction` included), the common definitions and the envelope, each also without
documentation.

## Tests

```bash
dotnet test sdk/stanford/Forestry.StanForD/Forestry.StanForD.slnx
```

The tests check the public surface, `Identification.Create`, `Metric`, the settings and their events, and the
machine key and contract number policies over a handwritten fragment (`test/Fragments/`). How the machine and the
definitions reach stems and logs is tested in
[Forestry.StanForD.Harvesting](../Forestry.StanForD.Harvesting/README.md#tests).
