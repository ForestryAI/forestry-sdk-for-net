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
dotnet test sdk/serialization/Forestry.Serialization.Xml/Forestry.Serialization.Xml.slnx
```

```powershell
dotnet test sdk/serialization/Forestry.Serialization.JsonLines/Forestry.Serialization.JsonLines.slnx
```

```powershell
dotnet test sdk/stanford/Forestry.StanForD/Forestry.StanForD.slnx
```

Expected: all pass; the collection tests in the core finish in under 10 seconds (SC-006).

## Validation scenarios

| Scenario | Where | Expected |
|---|---|---|
| A document's telemetries collected (US1) | core, memory factory | one set after the enumeration ends: one collection in call order (`Any`) or one per type (`FromType`) |
| A failing, broken-off or cancelled enumeration (US2) | XML tests, real enumerators | handler receives nothing; no buffer remains |
| Handler keeps, deletes, throws, waits (US3) | core | collections kept or deleted as told; all kept when it throws |
| Crash recovery (US4) | core, file factory in a temp folder | `ready/` sets handed on with groups as they were; `pending/` deleted; `kept/` untouched |
| Hand-built telemetries (US5) | core, `TelemetryEnumeration.Begin()` | handed on at `Complete`, deleted at `Dispose` |
| Masked StanForD samples into JSON Lines (US6) | StanForD tests, file factory | one collection per document (`Any`) or one Stem and one Log (`FromType`); lines equal telemetries; gzip equal to plain |

## Use it

```csharp
SerializeJsonLinesOptions writeOptions = new()
{
    Collecting = new CollectingOptions { Factory = new FileTelemetryCollectionFactory(@"C:\collections") }, // keeps by default
};
writeOptions.AddHarvesting();

await foreach (Telemetry telemetry in TelemetrySerialization.DeserializeAsync(document, readOptions))
{
    await TelemetrySerialization.SerializeAsync(telemetry, writeOptions);
}
// the enumeration ended: C:\collections\kept\{enumeration id}\collection.1.jsonl holds the document's
// stems and logs in read order (Grouping = TelemetryCollectionGrouping.FromType: Stem.1.jsonl and Log.1.jsonl,
// the shape for ADX external tables)
```
