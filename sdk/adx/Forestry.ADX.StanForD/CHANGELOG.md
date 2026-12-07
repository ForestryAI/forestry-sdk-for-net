# Release History

## 1.0.0-beta.1 (Unreleased)

### Features Added
- `UploadHarvestingAsync` uploads the stems and logs of a StanForD Harvesting document in one call; `AddHarvesting`
  adjusts its preset.
- `kusto/Harvesting.kql` creates external tables over the uploaded stems and logs, and `UniqueStems()` and `UniqueLogs()`,
  which give each stem and log once. A stem key used again after a machine's computer was wiped gives another stem
  when the stem number, diameter or species group differ, and another log when the stem number, length or diameters
  differ.
