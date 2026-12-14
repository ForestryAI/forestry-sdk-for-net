# Implementation Plan: Each stem stored once

**Branch**: `adx-003-identity-observer` | **Date**: 2026-12-11 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/003-identity-observer/spec.md`

**Status**: Draft, for the developer's review

## Summary

An upload configured with an identification puts an internal `IdentityObserver` in front of spec 001's
`TelemetryObserver` (R1). For each telemetry the blob definition keeps, the identification gives a scope, a key and a
fingerprint, and whether it is the stem or a log following it (R11). The first telemetry of a key decides: a stem's
butt log, which carries the whole fingerprint once `Log` has its stem's `DBH`; the later logs and the stem follow, and
nothing is held (R2). The first telemetry of a scope takes a 15-second lease on that scope's manifest,
`manifest/{identification}/{scope}.json` in the same container (R4, R5), waiting up to 30 seconds for another upload to
release it, and renews it every 10 seconds (R6). A stem whose key is in the manifest with the same fingerprint, or with
none, is a copy; any other is stored and added. After every blob is committed the manifests are saved, then released;
on any failure they are released unsaved, so a failure only ever duplicates stems (R7). The result counts copies and
lists the manifests (R9).

Forestry.ADX.StanForD offers three identifications, `forestry-ai` by default (R12). Forestry.StanForD.Harvesting's
`Stem` gains `ButtLogLength`, used by Forestry AI's fingerprint and by `UniqueStems()` (R3).

## Technical Context

**Language/Version**: C# on .NET 10 (`$(RequiredTargetFrameworks)`)

**Primary Dependencies**: unchanged (constitution A1): Forestry.Serialization, Forestry.Serialization.JsonLines,
Forestry.Core (System.ClientModel); the bridge adds nothing; `System.Text.Json` (in .NET) for the manifest

**Storage**: Blob Storage REST: Put Blob, Get Blob and Lease Blob, beside spec 001's Put Block and Put Block List

**Testing**: xUnit; spec 001's fake Blob Storage gains Put Blob, Get Blob and leases with a test clock (R13); masked
samples in the bridge; the manual check on a real cluster (SC-005)

**Target Platform**: any .NET 10 host

**Project Type**: three libraries touched (Forestry.ADX, Forestry.ADX.StanForD, Forestry.StanForD.Harvesting) and the
upload sample

**Performance Goals**: per upload, one lease, read and save per scope (normally one); per telemetry, a dictionary
lookup; the performance test within its margin (SC-006)

**Constraints**: bounded memory: the manifests in use (at most `MaxManifestSize` each) and one open decision per key, no telemetry held (C3, R2, R8);
nothing saved before every commit (FR-008); no network in tests (A3)

**Scale/Scope**: about 700 lines of source, 1,200 of tests, three READMEs and the `.kql` script

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Rule | How this plan meets it | Pre | Post |
|---|---|---|---|
| C0 Built on the SDK's own pieces | An observer (spec 006), Forestry.Core's pipeline for every call, the existing blob definition | Pass | Pass |
| C1 Blob Storage only | Put Blob, Get Blob, Lease Blob; no ADX call | Pass | Pass |
| C2 Layout is ADX's design | Collections unchanged; the manifest is no collection, sits outside `stem/` and `log/`, named from the telemetries and options (R5), and is in the README's layout section | Pass | Pass |
| C3 Bounded memory | Manifests capped by `MaxManifestSize`; scopes that never close split by the identification (R8); one open decision per key, no telemetry held (R2) | Pass | Pass |
| C4 Portable concepts | Counterparts in the data model | Pass | Pass |
| C5 Test-first | Shells per story, reviewed before code | Pass | Pass |
| C6 Design ownership | Every R is a proposal until the developer agrees; reviewed and agreed 2026-12-11 to 2026-12-13 | Pending | Pass |
| D0 Public documentation | XML docs; READMEs: identification, manifest, fingerprint and why, limits; examples are tests (FR-014) | Pass | Pass |
| S0 Credentials out of sight | Lease ids are not credentials; the `FingerprintMismatch` event holds the identification, manifest name, key and fingerprints, never a token, header or SAS (R14) | Pass | Pass |
| A1 References | No new package; the bridge still references only Forestry.ADX and Forestry.StanForD.Harvesting | Pass | Pass |
| A3 Tests | Fake Blob Storage, test clock, no sleeps, no network | Pass | Pass |
| A4 Masked samples only | Tests and examples use the masked samples | Pass | Pass |

Forestry.StanForD's constitution (it covers Forestry.StanForD.Harvesting too): `ButtLogLength` and `Log.DBH` are
derived members, like the dimensions already copied onto stems and logs. A configurable `MetricIdentification` broke
C1 as it stood (an `Id` of the machine key plus keys only), so C1 was amended to **3.0.0** (2026-12-13, #191): an `Id`
combines user ids and keys as an interpretation chooses, with a fingerprint where keys can start again; StanForD's is
the default and the only one the StanForD packages ship (R15). With 3.0.0, Pass; it takes effect on merge to `main`,
with this spec. Forestry.StanForD's README ("Identification") changes with it (FR-014).

## Project Structure

### Documentation (this feature)

```text
specs/003-identity-observer/
├── spec.md
├── plan.md              # this file
├── research.md          # R1-R15, and tracing (later)
├── data-model.md
├── quickstart.md
├── contracts/
│   └── public-api.md
└── tasks.md             # T001-T058, by user story
```

### Source Code

```text
sdk/azure/Forestry.ADX/
├── src/
│   ├── TelemetryIdentification.cs     # TelemetryIdentification, TelemetryIdentity, IdentityReaction (new)
│   ├── IdentityObserver.cs            # internal: scopes, open decisions per key, copies (new)
│   ├── Manifest.cs                    # internal: the JSON schema, read and write (new)
│   ├── ManifestNames.cs               # internal: escaping (R5) (new)
│   ├── ManifestOperations.cs          # internal: Put Blob, Get Blob, Lease Blob (new)
│   ├── ManifestLeases.cs              # internal: acquire, wait, renew on a timer, release (new)
│   ├── UploadOptions.cs               # CreateIdentification, MaxManifestWait, MaxManifestSize, InvalidIdentity, FingerprintMismatch
│   ├── AzureDataExplorerDiagnostics.cs # the Forestry-ADX event source: FingerprintMismatch event and counter (R14) (new)
│   ├── UploadResult.cs                # Ignored (renamed from LeftOut, done 2026-12-13), Copies, Manifests, UploadedManifest
│   └── AzureDataExplorerClient.cs     # observer chain; commit, then save, then release
├── test/
│   ├── Fixtures/FakeBlobStorage.cs    # Put Blob, Get Blob, leases, test clock
│   ├── Fixtures/TestIdentification.cs # a simple identification for the tests (new)
│   ├── ManifestTests.cs               # US1, US2 (FingerprintMismatch event and reactions), US6 (new)
│   ├── LeaseTests.cs                  # US3 (new)
│   ├── ManifestFailureTests.cs        # US4 (new)
│   └── PerformanceTests.cs            # SC-006
└── README.md

sdk/azure/Forestry.ADX.StanForD/
├── src/HarvestingIdentification.cs    # forestry-ai, papinet, stanford: Id and upload rule each (new)
├── src/HarvestingUpload.cs            # UseIdentification; AddHarvesting() uses forestry-ai
├── kusto/Harvesting.kql               # ButtLogLength; UniqueStems() groups by it
├── test/IdentificationTests.cs        # US5, SC-001, SC-002 on the masked samples (new)
├── test/KustoTests.cs                 # ButtLogLength column and grouping
└── README.md

sdk/stanford/Forestry.StanForD.Harvesting/
├── src/Metrics/Stem.cs                # ButtLogLength
├── src/Metrics/Log.cs                 # DBH, its stem's
├── src/MetricIdentification.cs        # abstract; StanForD's the default (new)
├── src/HarvestingOptions.cs           # MetricIdentification
├── src/Policies/StemPolicies.*.cs, LogPolicies.*.cs # one policy per file since 2026-12-13 (StemPolicies.Latitude.cs, ...); helpers StemMetrics, ConditionalMapping, Dimensions
├── src/Policies/*Policies.MetricIdentification.cs # renamed from IdentificationPolicies.cs; only Id, last; LogPolicies.Dimension.cs sets the stem's ButtLogLength, a log its stem's DBH
├── test/StemMetricTests.cs            # ButtLogLength; Log.DBH equals its stem's
├── test/IdentificationTests.cs        # MetricIdentification: StanForD's by default, a replacement used for stems and logs
└── README.md, CHANGELOG.md

samples/stanford/upload/               # prints Copies and Manifests
```

**Structure Decision**: the mechanism in Forestry.ADX, the interpretations in the bridge, the member in the package that
reads the documents, as the constitution's A1 divides them. The existing `IdentityTests.cs` (spec 001's blob names) keeps
its name; the new tests are named after manifests and leases to avoid confusion.

## Spec changes with this plan

- **FR-004 and its edge case**: scope names are escaped (R5), not mapped as blob names are, so two scopes never share a
  manifest.
- **FR-017 and US2 scenario 4** (developer, 2026-12-11): a reused key writes a `FingerprintMismatch` diagnostic event, and
  `UploadOptions.FingerprintMismatch` chooses `Set` (default), `Ignore` or `Fail`, the `IdentityReaction` also used by
  `InvalidIdentity` (R10, R14; states named 2026-12-13).
- **Assumptions**: the number of stems per contract and machine user is stated as unknown, not as small (R4).
- **FR-001, FR-010, FR-013, FR-015 and the edge case of a log whose stem never comes** (developer, 2026-12-13): the
  butt log decides, nothing is held, the key is recorded when its stem completes, and `Log` gains `DBH` (R2).
- **US5, FR-012 and FR-018** (developer, 2026-12-13): one identification setting in Forestry.ADX.StanForD configures
  both the metrics' `Id` and the upload; Forestry AI's `Id` is `{MachineUserID}_{contract}_{StemKey}` (R12, R15).

## Complexity Tracking

None: no rule needs an exception.
