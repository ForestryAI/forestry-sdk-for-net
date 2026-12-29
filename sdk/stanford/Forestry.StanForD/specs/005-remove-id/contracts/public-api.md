# Contract: public API

Everything here is a removal, and breaking. Nothing is added.

## Removed

| Package | Removed |
|---|---|
| Forestry.StanForD | `Metric.Id`, `Identification` with `Create` (both overloads) and `Delimiter` |
| Forestry.StanForD.Harvesting | `MetricIdentification`, `HarvestingOptions.MetricIdentification`, `Id` on `Stem` and `Log` |
| Forestry.StanForD.Forwarding | `MetricIdentification`, `ForwardingOptions.MetricIdentification`, `Id` on `PartialLoad` and `ObjectEnd` |
| Forestry.ADX.StanForD | `HarvestingIdentification.MetricIdentification`, `ForwardingIdentification.MetricIdentification` |

## Kept, with less to do

| Member | Before | After |
|---|---|---|
| `UseIdentification` | Set the upload's identification and replaced how documents are read | Sets the upload's identification only |
| `HarvestingUpload.CreateOptions`, `ForwardingUpload.CreateOptions` | Forestry AI's by default | The same |
| `Metric` | A required `Id` | No members |

## What users write instead

Leaving out duplicates after reading:

```csharp
// before
partialLoads.DistinctBy(load => load.Id);

// after: StanForD's members
partialLoads.DistinctBy(load => (load.MachineKey, load.LoadKey, load.PartialLoadKey));
```

One text per metric, for whoever wants it:

```csharp
string id = $"{stem.MachineKey}_{stem.StemKey}";
```

Choosing an interpretation when uploading does not change:

```csharp
options.AddHarvesting(harvesting => harvesting.UseIdentification(HarvestingIdentification.PapiNet));
```

In Kusto:

```kusto
external_table("Stems")
| summarize arg_max(HarvestingCreationTime, *) by Contract, MachineUserID, StemKey
```
