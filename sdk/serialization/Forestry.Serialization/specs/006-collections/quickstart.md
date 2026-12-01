# Quickstart: Collections

How to see spec 006 working. API in [contracts/public-api.md](contracts/public-api.md).

## Prerequisites

- .NET 10 SDK; the repository built (`dotnet build` in each package folder).
- For real documents only: `STANFORD_HPR_FOLDER` set to a local folder outside the repository.

## Run the tests

```powershell
dotnet test sdk/serialization/Forestry.Serialization/Forestry.Serialization.slnx
```

```powershell
dotnet test sdk/serialization/Forestry.Serialization.Xml
```

```powershell
dotnet test sdk/serialization/Forestry.Serialization.JsonLines
```

```powershell
dotnet test sdk/stanford/Forestry.StanForD
```

Expected: all pass; the collection tests in the core finish in under 10 seconds (SC-006).

## Validation scenarios

| Scenario | Where | Expected |
|---|---|---|
| A document's Stem and Log telemetries collected (US1) | core, memory store | one collection in call order (mixed) or one per type (separated), handed on only after the enumeration ends |
| A failing, broken-off or cancelled enumeration (US2) | XML tests, real enumerators | handler hears nothing; store empty |
| Handler keeps, deletes, throws, waits (US3) | core | bytes kept or deleted as told; exception after all others handed on |
| Crash recovery (US4) | core, file store in a temp folder | `ready/` handed on; `open/` and `sealed/` deleted; `kept/` untouched |
| Hand-built telemetries (US5) | core, `TelemetryEnumeration.Begin()` | sealed on `Complete`, abandoned on `Dispose` |
| Masked StanForD samples into JSON Lines (US6) | StanForD tests, file store | one collection per document (mixed) or one Stem and one Log (separated); lines equal telemetries; gzip equal to plain |

## Use it

```csharp
SerializeJsonLinesOptions writeOptions = new()
{
    Collecting = new CollectingOptions { Store = new FileCollectionStore(@"C:\collections") }, // keeps by default
};
writeOptions.AddHarvesting();

await foreach (Telemetry telemetry in TelemetrySerialization.DeserializeAsync(document, readOptions))
{
    await TelemetrySerialization.SerializeAsync(telemetry, writeOptions);
}
// the enumeration ended: C:\collections\kept\ holds this document's collection, stems and logs in read order
// (SeparateTelemetryTypes = true: kept\Stem\... and kept\Log\..., the shape for ADX external tables)
```
