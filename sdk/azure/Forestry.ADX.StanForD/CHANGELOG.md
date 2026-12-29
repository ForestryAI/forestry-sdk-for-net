# Release History

## 1.0.0-rc.5 (Unreleased)

### Breaking Changes
- **Stored metrics have no `Id`** (StanForD spec 005), and `kusto/Harvesting.kql` and `kusto/Forwarding.kql` declare no
  such column. `UniqueStems()`, `UniqueLogs()`, `UniquePartialLoads()` and `UniqueObjectEnds()` never used it and give
  the same. A query of your own that uses `Id` must name members instead.
- `MetricIdentification` on `HarvestingIdentification` and `ForwardingIdentification` is removed.
- Upgrade Forestry.StanForD, Forestry.StanForD.Harvesting, Forestry.StanForD.Forwarding and Forestry.ADX.StanForD
  together: an older one calls what is removed here.

### Bugs Fixed
- `UseIdentification` keeps the reading options you have set (`CreateDeserializeOptions`). It used to replace them,
  without saying so. What is taken for a copy, and the manifests, are unchanged.

## 1.0.0-rc.4 (2026-12-22)

### Features Added
- **`UploadForwardingAsync`** uploads the partial loads and object ends of a StanForD Forwarding document in one call,
  with a preset that `AddForwarding` adjusts, shaped as Harvesting's (ADX spec 005).
- **`ForwardingIdentification`** `ForestryAI` (the preset's) and `StanForD`: a partial load or object end stored before
  is left out. Forwarding's manifests are apart from Harvesting's.
- **`kusto/Forwarding.kql`** creates the external tables `PartialLoads` and `ObjectEnds`, and the functions
  `UniquePartialLoads()` and `UniqueObjectEnds()`, which give each once.

### Other Changes
- Depends on Forestry.StanForD.Forwarding 1.0.0-rc.1, new, and on Forestry.StanForD.Harvesting 1.0.0-rc.2: an empty element is uploaded
  as an empty text, no longer as `null`, and a stem or log without a key fails the upload.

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
