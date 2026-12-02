# Quickstart: Observing a deserialization

How to see spec 006 working. API in [contracts/public-api.md](contracts/public-api.md).

## Run the tests

```powershell
dotnet test sdk/serialization/Forestry.Serialization/Forestry.Serialization.slnx
```

```powershell
dotnet test sdk/serialization/Forestry.Serialization.Xml/Forestry.Serialization.Xml.slnx
```

```powershell
dotnet test sdk/stanford/Forestry.StanForD/Forestry.StanForD.slnx
```

Performance, without observer factories (SC-003), before and after:

```powershell
dotnet test sdk/serialization/Forestry.Serialization.Xml/Forestry.Serialization.Xml.slnx -s sdk/serialization/Forestry.Serialization.Xml/test/Performance.runsettings
```

## Validation scenarios

| Scenario | Where | Expected |
|---|---|---|
| Observe asynchronously (US1) | XML tests | each telemetry heard before the consumer, in order; completion once, before the loop ends; reading waits for each call |
| Ends other than completion (US2) | XML tests | broken document, cancellation, `break`, failing observer: one `OnError`, never completion; the right exception |
| Observe synchronously (US3) | XML tests | `IObserver<Telemetry>` hears everything; async observer factories refused on the sync path |
| Several observer factories and documents (US4) | XML tests | observers per deserialization, in order; nothing crosses documents |
| A client's collections (US5) | StanForD tests | one sealed stems and one sealed logs stream per masked sample; lines equal telemetries; abandoned when cut short |

## Use it

```csharp
DeserializeXmlOptions options = new DeserializeXmlOptions().AddHarvesting();
options.AsyncObservers.Add(() => new CollectingObserver(writeOptions));   // a new observer per document

await foreach (Telemetry telemetry in TelemetrySerialization.DeserializeAsync(document, options))
{
    // the observer already wrote it; the loop can do anything else, or nothing
}
// the observer heard OnCompletedAsync before the loop ended, and sealed its collections
```
