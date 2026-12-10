# Release History

## 1.0.0-beta.1 (Unreleased)

### Features Added
- A package of its own for StanForD Harvesting (`hpr`), built on Forestry.StanForD, which keeps what StanForD's
  production messages share (StanForD spec 003, #188). `Stem`, `Log`, `HarvestedProductionHeader`, their parts
  and policies, `CuttingReason`, `ProcessingCategory`, `CoordinateReferenceSystem`, `HarvestingOptions` and
  `AddHarvesting()` moved here from Forestry.StanForD unchanged, in namespace `Forestry.StanForD.Harvesting`;
  `AddHarvesting()` calls Forestry.StanForD's `AddStanForD()` first. Their earlier history is in
  [Forestry.StanForD's CHANGELOG](../Forestry.StanForD/CHANGELOG.md).
