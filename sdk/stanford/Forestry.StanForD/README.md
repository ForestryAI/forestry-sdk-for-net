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

## What it holds

What a document measures depends on its message (a Harvesting document stems and logs, a Forwarding document
loads), but every production message is read against the same machine and common definitions. Those stay
here, in namespace `Forestry.StanForD`:

- **`Dimensions`**: the `Machine` and the object, species group, operator and product definitions, read so
  their names and identifiers can be copied onto a message's metrics. They never come out themselves.
- **`Parts`**: the telemetries that carry a definition's values one level down (`SubObject`,
  `ContactInformation`, `ClassifiedProductDefinition`, `ProductDestination`, `LoggingContractor`), whose
  policies copy them onto their definition or the machine.
- **`Policies`**: keeping the machine and the definitions in the deserialization context, and failing a
  definition read before any machine user id.
- **Tools for message packages**:
  - `AddStanForD()` registers the shared telemetries and their policies; a message package's own options call
    it first (`AddHarvesting()` does).
  - `StanForDContext` finds the machine, its user id, an object or a definition in the deserialization
    context for a metric, failing with an `InvalidDataException` that names what is missing.
  - `Identification` formats the parts of an `Id`.
  - `[StanForDCategory]` names the StanForD element and attribute values a member takes, and
    `StanForDCategoryAttribute.Members<T>()` reads them for a policy.
  - `StanForDEnumConverter<TEnum>` reads and writes StanForD texts with spaces (e.g. "Other manual").

## Identification

**A metric is identified the way StanForD intends: its machine's `MachineKey`, then the keys that make it unique
within the machine.** A stem is `{MachineKey}_{StemKey}`, a log `{MachineKey}_{StemKey}_{LogKey}`, built by each
message package with `Identification.Create`. The same stem read from two documents gets the same `Id`, so a copy can
be recognised and counted once downstream.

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
- **Keys are reused against StanForD**: the same `Id` can come back with another stem number, diameter or species
  group. [Forestry.ADX.StanForD](../../azure/Forestry.ADX.StanForD/README.md)'s `UniqueStems()` tells such stems apart.

A document without a `MachineKey`, or with an empty one, fails: its metrics cannot be identified.

**Why `_`**: it needs no encoding in URLs, blob paths, KQL, JSON, CSV or file names, and papiNet's use case 05 writes
a log id as `StemKey_LogKey`. The schema does not exclude `_` from a `MachineKey` (nor from user ids), yet it cannot
make two `Id`s equal: keys are digits, and each kind of metric has a fixed number of them, so the last parts of an
`Id` are always its keys.

**Why keys are `int`**: the schema types keys as `unsignedLong` (`LogKey` `positiveInteger`, unbounded) without
saying why. 2.1 billion stems is beyond a machine's lifetime, so the packages hold keys as `int`; a wider key fails
where it is read, naming the member (#197).

Other interpretations of a stem's identity, such as papiNet's, are built from the metric's members elsewhere; the
contract number, the machine user id and the definitions' keys are dimensions of their own.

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

The tests check the public surface. The machine and the definitions are tested through Harvesting documents,
in [Forestry.StanForD.Harvesting](../Forestry.StanForD.Harvesting/README.md#tests), until spec 003's tools have
tests of their own here.
