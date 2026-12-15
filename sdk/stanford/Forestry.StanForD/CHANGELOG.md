# Release History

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
