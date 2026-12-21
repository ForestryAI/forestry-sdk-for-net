# Implementation Plan: Upload Forwarding documents

**Branch**: `adx-005-forwarding` | **Date**: 2026-12-21 | **Spec**: [spec.md](spec.md)

**Status**: Agreed by the developer, 2026-12-21

## Summary

Forestry.ADX.StanForD gains Forwarding beside Harvesting, with the same three public types (R1). Forestry.ADX does not
change. The folder and name rules move to shared internal types (R2). Copies are left out by an identification whose
manifests are apart from Harvesting's (R3). A script defines the tables and queries in ADX (R7).

A throwaway version stored 371 partial loads and 5 object ends from the 217 masked documents, in every order tried
([research.md](research.md)).

## Technical Context

**Language/Version**: C# on .NET 10 (`$(RequiredTargetFrameworks)`)

**Primary Dependencies**: Forestry.ADX, Forestry.StanForD.Harvesting and, new, Forestry.StanForD.Forwarding (project
reference)

**Storage**: Blob Storage, through Forestry.ADX

**Testing**: xUnit; Blob Storage in memory; the 6 committed Forwarding documents, and all 217 where they are present

**Constraints**: bounded memory (C3); no network in tests (A3); nothing public removed or changed

**Scale/Scope**: about 350 lines of source, 600 of tests, a script, a README and an option in the upload sample

## Constitution Check

| Rule | How this plan meets it | Result |
|---|---|---|
| C0 Built on the SDK's own pieces | Presets for the existing client; no new reader, writer or pipeline | Pass |
| C1 Blob Storage only | The user runs the script; nothing calls ADX | Pass |
| C2 Layout is ADX's design | One telemetry type per folder; the README and script declare both | Pass |
| C3 Bounded memory | Manifests are capped by `MaxManifestSize`; a performance test | Pass |
| C4 Portable concepts | Counterparts in [data-model.md](data-model.md) | Pass |
| C5 Test-first | Shells for each story, reviewed before code | Pass |
| C6 Design ownership | R1-R8 agreed by the developer, 2026-12-21 | Pass |
| D0 Public documentation | XML docs; the README's examples are tests | Pass |
| S0 Credentials out of sight | Nothing new touches credentials | Pass |
| A1 References | With the amendment below | Pass |
| A3 Tests | Labelled steps, no network | Pass |
| A4 Masked samples only | Only the repository's masked documents | Pass |

### Amendment 1.3.0 (MINOR), agreed 2026-12-21

- **Scope**: the bridge's examples add `AddForwarding` and `UploadForwardingAsync`.
- **A1**: "the bridge Forestry.ADX.StanForD references Forestry.ADX **and the StanForD packages that read a message,
  Forestry.StanForD.Harvesting and Forestry.StanForD.Forwarding** (and what they bring, Forestry.StanForD included) and
  nothing else."
- **Reason**: Forwarding documents are now read by a package of their own.

## Source Code

```text
sdk/azure/Forestry.ADX.StanForD/
├── src/
│   ├── Forestry.ADX.StanForD.csproj      # references Forestry.StanForD.Forwarding
│   ├── ContractPartitions.cs             # internal, from HarvestingBlobDefinition (R2)
│   ├── MachineName.cs                    # internal, from HarvestingBlobDefinition (R2)
│   ├── HarvestingBlobDefinition.cs       # uses them; nothing else changes
│   ├── ForwardingBlobDefinition.cs       # new
│   ├── ForwardingIdentification.cs       # new
│   └── ForwardingUpload.cs               # new
├── kusto/Forwarding.kql                  # new
├── test/
│   ├── Fixtures/MaskedSamples.cs         # the Forwarding documents
│   ├── ForwardingUploadTests.cs          # US1
│   ├── ForwardingIdentificationTests.cs  # US2, US4
│   ├── ForwardingKustoTests.cs           # US3
│   ├── PerformanceTests.cs               # SC-002
│   ├── HarvestingUploadTests.cs          # Bridge_ItShould_ReferenceOnlyWhatItBridges allows the new reference
│   └── ReadmeTests.cs                    # the new examples
├── README.md, CHANGELOG.md
samples/stanford/upload/                  # --message forwarding (R8)
sdk/azure/Forestry.ADX/.specify/memory/constitution.md   # 1.3.0
```

The one existing test that changes is the list of allowed references, which must name the new one (SC-004).

## Order

1. Setup: the amendment, the reference, and R2 with Harvesting's tests unchanged.
2. US1 and US2 together make the first useful version; then US3, US4, and the README and sample.

## Release

Until Forestry.StanForD.Forwarding is released, the release workflow refuses this package. The order is
Forestry.StanForD, Forestry.StanForD.Harvesting, Forestry.StanForD.Forwarding, then Forestry.ADX.StanForD.

## Complexity Tracking

None: no rule needs an exception.
