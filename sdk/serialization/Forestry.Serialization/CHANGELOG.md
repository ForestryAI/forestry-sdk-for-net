# Release History

## 1.0.0-rc.1 (2026-12-14)

The first release, on nuget.org. Earlier work went by the name Forestry.Deserialize and was never released.

### Features Added
- **Telemetries**: flatten a document into flat records in one forward pass, one instance of your own class
  (`Telemetry`) per occurrence, handed out as soon as it is complete. Every member is a single value, checked
  when the options lock.
- **Reading**: synchronous over memory and strings, asynchronous over a `PipeReader` or `Stream`
  (`TelemetrySerialization`, `DeserializeOptions`). Telemetries of several types nest in one pass, each knowing
  its parent.
- **Policies**: `DefinitionPolicy` chooses a type's members; `EnumerationPolicy` acts as telemetries are built
  and complete, and decides through the `DeserializeContext` what comes out and how long it is kept
  (`MaxContextTelemetries` bounds it).
- **Observing**: `DeserializeOptions.Observers` and `AsyncObservers` create observers per deserialization, which
  hear each telemetry and then its completion or error.
- **Writing**: `SerializeOptions` with a format's `TelemetryWriter`; `Serialize`/`SerializeAsync` to a `Stream` or
  a `PipeWriter`; `BoundedTelemetryStream` and `BoundedTelemetryPipeWriter` count telemetries and bytes and say
  when a collection is full.
- **Converters**, read and write, built in for primitives, enums (by name, `[EnumMemberName]`, or number),
  `DateOnly`, `TimeOnly` and `TimeSpan`; per-member converter factories; object converters for writing.
