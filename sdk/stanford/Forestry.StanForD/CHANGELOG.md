# Release History

## 1.0.0-rc.3 (Unreleased)

### Breaking Changes
- **`Metric.Id` and `Identification` are removed** (StanForD spec 005). `Id` only joined members that a metric has
  anyway. Use the members instead, e.g. `(stem.MachineKey, stem.StemKey)`, or join them:
  `$"{stem.MachineKey}_{stem.StemKey}"` gives the text `Identification.Create` gave.
- Upgrade Forestry.StanForD, Forestry.StanForD.Harvesting, Forestry.StanForD.Forwarding and Forestry.ADX.StanForD
  together: an older one calls what is removed here.

## 1.0.0-rc.2 (2026-12-22)

### Features Added
- **Shared by Harvesting and Forwarding**, moved from Forestry.StanForD.Harvesting: `UnmatchedOccurrence`,
  `CoordinateReferenceSystem`, `Latitude` and `Longitude` (StanForD spec 004). `TryGetSigned` is new: it gives a
  coordinate its sign, and says when its category is unknown.
- **Long keys**: `Identification.Create` also takes `long` keys, for keys of up to 18 digits. An `int` key gives the
  same text as before.
- **`ObjectDefinition.StartDate`**, `null` when missing.
- **`StanForDContext.WarnRequiredValueMissing`**, for message packages: writes the new warning `RequiredValueMissing`,
  naming the element, to the `Forestry-StanForD` event source.

### Breaking Changes
- `Latitude.Value` and `Longitude.Value` are `decimal?`, `null` when the element is empty, so a message package can tell
  that from 0 degrees. Harvesting's values are the same.
- `AddStanForD()` called a second time on the same options throws `InvalidOperationException`. One options object reads
  one message. Reading used to fail later, without naming the cause.

## 1.0.0-rc.1 (2026-12-14)

The first release, on nuget.org.

### Features Added
- **What StanForD 2010's production messages share**, for message packages such as Forestry.StanForD.Harvesting:
  the machine, the common definitions (objects, sub-objects, species groups, products, operators), their parts and
  policies. `AddStanForD()` registers them, with `StanForDOptions`.
- **Metrics**: `Metric`, a `Telemetry` with an `Id`. StanForD's identification is the default:
  `{MachineKey}_{StemKey}`, built with `Identification.Create`; the README's "Identification" gives the sources and
  limits.
- **For message packages**: `StanForDContext` finds the machine, an object or a definition in the deserialization
  context; `StanForDEnumConverter<TEnum>` reads StanForD texts with spaces into enums; `[StanForDCategory]` names
  the element and attribute values a member takes.
- `schemas/` holds the StanForD 2010 schemas at V4p1.

### Known Issues
- Telemetry types match their element name anywhere in a document, and a telemetry type and a member may share an
  element name; the coordinates rely on this (#110).
