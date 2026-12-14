# Release History

## 1.0.0-beta.1 (Unreleased)

### Features Added
- `Stem.ButtLogLength`, the machine length of the stem's first log (0 without logs), and `Log.DBH`, its stem's diameter
  at breast height: with the stem number, the values a copy of a stem always repeats (ADX spec 003, R3).
- `HarvestingOptions.MetricIdentification` chooses how a stem's and a log's `Id` are built; `MetricIdentification.StanForD`
  by default, as before (Forestry.StanForD constitution 3.0.0, C1). The identification policies became metric
  identification policies that only set `Id`, after every other policy; the dimensions they set moved to the dimension
  policies.
- A package of its own for StanForD Harvesting (`hpr`), built on Forestry.StanForD, which keeps what StanForD's
  production messages share (StanForD spec 003, #188). `Stem`, `Log`, `HarvestedProductionHeader`, their parts
  and policies, `CuttingReason`, `ProcessingCategory`, `CoordinateReferenceSystem`, `HarvestingOptions` and
  `AddHarvesting()` moved here from Forestry.StanForD unchanged, in namespace `Forestry.StanForD.Harvesting`;
  `AddHarvesting()` calls Forestry.StanForD's `AddStanForD()` first. Their earlier history is in
  [Forestry.StanForD's CHANGELOG](../Forestry.StanForD/CHANGELOG.md).
