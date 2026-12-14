# Release History

## 1.0.0-beta.1 (Unreleased)

### Features Added
- `HarvestingIdentification` `ForestryAI`, `PapiNet` and `StanForD`, and `UseIdentification`, which sets both a stem's
  and a log's `Id` and the upload's identification from one choice (ADX spec 003, #191). The preset uses `ForestryAI`,
  so a stem stored before is left out with its logs: `{MachineUserID}_{contract}_{StemKey}`, a manifest per contract
  and machine user id, and the fingerprint stem number, `DBH` and butt log length.
- `kusto/Harvesting.kql`: `Stems` gains `ButtLogLength` and `Logs` gains `DBH`, and `UniqueStems()` groups by the
  butt log length instead of the species group.
- The external tables gain `MachineKey` and `MachineOwnerID`, and `Stems` the tree's position when felled
  (`AttachmentCenterLatitude`, `AttachmentCenterLongitude`, `AttachmentCenterAltitude`), as Forestry.StanForD.Harvesting
  uploads them (StanForD spec 003).
- `UniqueStems()` and `UniqueLogs()` group by named columns (contract, machine user id, stem key, and the log key for a
  log), never by `Id`, which is StanForD's machine key and stem key; the counts are unchanged.
- A stem or log whose operational contract number is empty, or holds anything but digits, fails the upload with
  `InvalidDataException` (StanForD spec 003, FR-022, FR-023).
- `UploadHarvestingAsync` uploads the stems and logs of a StanForD Harvesting document in one call; `AddHarvesting`
  adjusts its preset.
- `kusto/Harvesting.kql` creates external tables over the uploaded stems and logs, and `UniqueStems()` and `UniqueLogs()`,
  which give each stem and log once. A stem key used again after a machine's computer was wiped gives another stem
  when the stem number, diameter or species group differ, and another log when the stem number, length or diameters
  differ.
