# Release History

## 1.0.0-rc.3 (Unreleased)

### Breaking Changes
- **`Id` on `Stem` and `Log`, `MetricIdentification` and `HarvestingOptions.MetricIdentification` are removed**
  (StanForD spec 005). Every other member has the same values. The README's "Identification" says which members to use.
- Upgrade Forestry.StanForD, Forestry.StanForD.Harvesting, Forestry.StanForD.Forwarding and Forestry.ADX.StanForD
  together: an older one calls what is removed here.

## 1.0.0-rc.2 (2026-12-22)

### Breaking Changes
- `UnmatchedOccurrence`, `CoordinateReferenceSystem`, `Latitude` and `Longitude` moved to Forestry.StanForD, since
  Forwarding uses them too (StanForD spec 004). Code naming one of them needs `using Forestry.StanForD;`. Every value
  and `Id` of `Stem` and `Log` is the same.
- A stem or log whose key is missing, empty or 0, and a document with an empty creation date, fail, naming it. The key
  used to come out as 0, in the `Id` too, and the date as the year 1.

### Bugs Fixed
- An empty element, e.g. `<MachineOwnerID></MachineOwnerID>`, gives an empty text. It gave `null`, although the members
  are not nullable, and so `null` in JSON Lines.

## 1.0.0-rc.1 (2026-12-14)

The first release, on nuget.org.

### Features Added
- **StanForD Harvesting (`hpr`) documents flattened into `Stem` and `Log`** in one forward pass:
  `AddHarvesting()` on `DeserializeXmlOptions`, built on Forestry.StanForD. The header, the machine and the
  definitions are read but never handed out; their values are copied onto each stem and log, so no query needs a join.
- **Stems**: keys, stem number, object, sub-object, species group, operator, contractor, the base machine's and the
  tree's positions, boom positioning, `DBH` and `ButtLogLength`.
- **Logs**: keys, product and destination, machine (M1) volumes (measured or estimated), diameters and length, set
  from their StanForD categories, and `DBH`. A category matching no member fails, or is ignored with
  `HarvestingOptions.Unmatched`.
- **Identification**: `HarvestingOptions.MetricIdentification` chooses how `Id` is built, StanForD's
  (`{MachineKey}_{StemKey}[_{LogKey}]`) by default.
- **Writing**: `AddHarvesting()` on `SerializeOptions` writes stems and logs with their enums as StanForD texts; a
  document makes the round trip to JSON Lines.

### Known Issues
- A stem of a sub-object its document does not define keeps its `SubObjectKey`, with the sub-object's name and user
  id empty; the README's "Known problems" says more.
