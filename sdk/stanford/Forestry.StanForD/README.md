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

**StanForD has no global identifier for a stem or a log.** Every key it gives is unique only within a
scope of its own:

| Part | Set by | Unique within |
|---|---|---|
| `StemKey`, `LogKey` | the machine | the machine's own `MachineKey` (a stem key resets when that changes); a log key within its stem |
| `MachineKey` | the machine | meant as a GUID, but machines write other values (most real ones are 18 digits) and nothing registers it; StanForD itself tells users of the data to identify a machine by its `MachineUserID` instead. **Not read.** |
| `MachineUserID` | a person or business, likely the logging organisation | that organisation, at best |
| `OperationalContractNumber` | the forest industry | likely the Swedish forest industry, not globally |

So Harvesting's `Id` = `{operational contract number}-{machine user id}-{stem key}[-{log key}]` is as unique
as these parts together, which is never global: two organisations can give their machines the same user id. A
part holding a dash can also make two identifiers the same text, since the parts are not escaped.
Ingesting into one big-data store needs a scope of its own around `Id` (for example the sender or the
organisation). Registers that do identify machines are outside StanForD and outside this package; papiNet
messages refer to them (`MeasuringUnitIdentifier`).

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
