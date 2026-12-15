# Release History

## 1.0.0-rc.3 (2026-12-15)

### Other Changes
- Depends on Forestry.ADX 1.0.0-rc.3: Harvesting uploads of one contract and machine from one client wait for each
  other in order instead of timing out (#219), and `UploadHarvestingAsync`'s result gives `Timings`.

## 1.0.0-rc.2 (2026-12-14)

### Other Changes
- Depends on Forestry.ADX 1.0.0-rc.2, which reuses its token instead of asking the credential on every request (#222).

## 1.0.0-rc.1 (2026-12-14)

The first release, on nuget.org.

### Features Added
- **`UploadHarvestingAsync`** uploads the stems and logs of a StanForD Harvesting document in one call, with a preset
  that `AddHarvesting` adjusts. A stem or log whose operational contract number is empty or holds anything but digits
  fails the upload.
- **Identifications**: `HarvestingIdentification` `ForestryAI` (the preset's), `PapiNet` and `StanForD`, and
  `UseIdentification`, which sets both a stem's and a log's `Id` and the upload's rule from one choice. With
  `ForestryAI`, a stem stored before is left out with its logs.
- **`kusto/Harvesting.kql`** creates the external tables `Stems` and `Logs` over the uploaded blobs, and the functions
  `UniqueStems()` and `UniqueLogs()`, which give each stem and log once.
