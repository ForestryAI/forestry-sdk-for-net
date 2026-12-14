# Quickstart: Each stem stored once

How to check the feature end to end. Paths are relative to the repository root.

## Automated

```powershell
dotnet test sdk/stanford/Forestry.StanForD.Harvesting/Forestry.StanForD.Harvesting.slnx
dotnet test sdk/azure/Forestry.ADX/Forestry.ADX.slnx
dotnet test sdk/azure/Forestry.ADX.StanForD/Forestry.ADX.StanForD.slnx
dotnet test sdk/azure/Forestry.ADX/test/Forestry.ADX.Tests.csproj --filter Category=Performance
dotnet test samples/stanford/Forestry.Samples.StanForD.slnx
```

No network: Blob Storage is the in-memory fake, with leases ([research R13](research.md)).

| # | Scenario | Expected | Story | Result, 2026-12-13 |
|---|---|---|---|---|
| 1 | The 20 documents of 03687424, oldest first, each identification | 6,024 stems, 16,659 logs stored | US1, US5, SC-001 | passed: each identification, 9 orders (`IdentificationTests.StoreTheContractsStemsOnce`) |
| 2 | The same, newest first and shuffled | the same counts | US1, SC-001 | passed: the same test, newest first and shuffled |
| 3 | A document of copies only | no blob, every stem and log counted in `Copies` | US1 | passed (`ManifestTests.WhenADocumentHoldsOnlyCopies`; the sample's second run) |
| 4 | A document uploaded twice | the second stores nothing; manifest unchanged | US1 | passed (`ManifestTests`, `IdentificationTests.WhenADocumentComesTwice`) |
| 5 | The simulated wipe, `forestry-ai` | at least 99.9% of the reused keys' stems stored | US2, SC-002 | passed: at least 99.9% (`IdentificationTests.AfterAWipe`) |
| 6 | A reused key, `papinet` | dropped as a copy | US2 | passed (`ManifestTests.WithoutFingerprints`) |
| 7 | Two uploads of one scope at once | each stem once; the second waited | US3, SC-004 | passed (`LeaseTests.WhenAnotherUploadHoldsTheManifest`) |
| 8 | A manifest held past `MaxManifestWait` | `TimeoutException` naming it, nothing committed | US3 | passed (`LeaseTests.WhenTheWaitIsTooLong`) |
| 9 | An upload outliving a lease | renewed; saved at the end | US3 | passed (`LeaseTests.WhenItOutlivesItsLease`: 2 renewals in 20 s, 4 in all) |
| 10 | A failure before, during and after the commits | no stem lost; duplicates only after the commits | US4, SC-003 | passed (`ManifestFailureTests`, 10 cases; `LeaseTests` for a lost lease) |
| 11 | `papinet`: a stem key again in another object | stored | US5 | passed (`IdentificationTests.WhenTheObjectDiffers`) |
| 12 | A `MachineKey` that is not a GUID; a machine user id with `ö`, space and `/` | compared as written; the manifest's name escaped (R5) | US5 | passed (`IdentificationTests.WhenTheMachineKeyIsWrittenOtherwise`; `ManifestTests.Create_ItShould_EscapeEveryOtherCharacter`) |
| 13 | `Copies` and `Manifests` in the result | counts by type; each manifest's name, keys added, saved | US6 | passed (`ManifestTests.CountCopiesBesideIgnored`, `ListTheManifestsInTheResult`; `ReadmeTests`) |
| 14 | `ButtLogLength` on stems; `UniqueStems()` groups by it | the first log's length; 6,024 stems for 03687424 in `KustoTests` | FR-015 | passed (`StemMetricTests`; `KustoTests.UniqueStems_ItShould_CountTheContractsStems`) |
| 15 | `DBH` on logs | every log's `DBH` equals its stem's | FR-015 | passed (`StemMetricTests.MaskedSamples_ItShould_GiveButtLogLengthAndLogDbhFromTheirStems`) |
| 16 | A document cut inside a stem, then the complete document | the first stores the cut stem's logs, records no key; the second stores the stem | FR-010, FR-013 | passed for the first upload, with `InvalidIdentity` `Set` or `Ignore` (`ManifestTests.WhenAReadingNeverComes`); `Fail`, the default, commits nothing. The second upload follows from the key not being recorded, not tested on its own |
| 17 | Logs reach the writer as they come, under each identification | no telemetry held; one open decision at a time | FR-013 | passed (`ManifestTests.PassPartsOnBeforeTheirReadingCompletes`; `IdentificationTests.GiveTheButtLogItsStemsFingerprint`) |
| 18 | `UseIdentification` with each identification | `Id`s as R12's table; copies decided by the same identification | US5, FR-018 | passed (`IdentificationTests.UseIdentification_ItShould_SetTheIdsAndTheManifests`) |
| 19 | Performance test with an identification | within its margin | SC-006 | passed with the manifest's own growth as extra margin, 2% slack (`PerformanceTests` of both packages; see T054) |

## By hand, on a real cluster (SC-005)

With the setup of [spec 001's quickstart](../001-blob-collections/quickstart.md) (an empty container, the data role,
`Harvesting.kql` with `ButtLogLength`):

1. Upload the 20 documents of 03687424 with the upload sample.
2. `external_table("Stems") | count` and `UniqueStems() | count` both give 6,024; `external_table("Logs") | count` and
   `UniqueLogs() | count` both give 16,659.
3. Upload them again: no blob is committed, and the sample reports 54,684 stems and 164,800 logs as copies.
4. In the portal, `manifest/forestry-ai/03687424-{machine user id}.json` holds 6,024 keys.
5. Upload two documents at once from two terminals: both succeed, and the counts stay as in step 2.

**Run on 2026-12-14** (a Dev cluster and a storage account in North Europe; Sweden Central had failed before):

| Step | Result |
|---|---|
| 1 | The first upload committed 6,024 stems and 16,659 logs. An earlier run from `main`, without the identity observer, committed 54,684 and 164,800 as spec 001 does; the container was emptied and the run repeated |
| 2 | `external_table` and `Unique…()` counts equal: 6,024 stems, 16,659 logs |
| 3 | Nothing committed; one document's copies printed as `Log 16659, Stem 6024`; manifest `0 added, saved` |
| 4 | `manifest/forestry-ai/03687424-96480.json`: 6,024 keys in 155,120 bytes, 25.7 bytes a key (R4 estimated about 25) |
| 5 | **Not as expected**: run beside step 3 (container not empty), one upload finished and the other failed with `TimeoutException` naming the manifest, nothing committed. Likely starvation: the first process uploads 20 documents back to back, releasing and re-leasing the manifest within milliseconds, while the waiter retries at most every 2 s; the 20 documents took 4-5 minutes, far past `MaxManifestWait` (30 s). No stem lost or duplicated. Follow-up #219; the sample crashed on the exception instead of reporting it, fixed |
