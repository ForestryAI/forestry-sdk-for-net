# Implementation Plan: Collections of telemetries to Blob Storage for ADX

**Branch**: `adx-setup` | **Date**: 2026-12-02 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/001-blob-collections/spec.md`

**Status**: Agreed by the developer (2026-12-02), including R3, R7 and R11 as drafted

## Summary

`AzureDataExplorerClient` uploads one document per call, from a `Stream` or a `PipeReader`, with a
upload options (deserialize options, a blob definition factory, sizes). An observer of its own, given to the
upload's deserialize options through a factory (R7), gathers telemetries into collections of
one partition each, as the upload's blob definition gives them (an abstraction bridges implement and may
cache in, R8), writes them as JSON Lines through bounded writers, and puts each block as its
own gzip member to Blob Storage while the document is read (R5, R6). Only once the document has been read
completely are the block lists committed, never overwriting a blob, under
`{folder}/year=…/month=…[/day=…]/{key}={value}…/{source}-{created}-{first}.jsonl.gz` with the first and last in metadata
(R3, R8). Everything goes through Forestry.Core's pipeline with a bearer token per try (R2). The bridge
Forestry.ADX.StanForD adds the Harvesting preset, its `HarvestingBlobDefinition` (a path interpolated once per
contract and document, R9) and `UploadHarvestingAsync` (R10).

## Technical Context

**Language/Version**: C# on .NET 10 (`$(RequiredTargetFrameworks)`)

**Primary Dependencies**: Forestry.Serialization.JsonLines, Forestry.Core (System.ClientModel 1.17.0);
the bridge: Forestry.ADX, Forestry.StanForD; tests: xUnit, Azure.Identity (README tests only) (R1, R13)

**Storage**: Azure Blob Storage block blobs, through its REST API (Put Block, Put Block List) (R3)

**Testing**: xUnit; an in-memory fake Blob Storage behind `HttpClientPipelineTransport`; masked StanForD
samples in the bridge (R13)

**Target Platform**: any .NET 10 host

**Project Type**: two libraries (`sdk/azure/Forestry.ADX`, `sdk/azure/Forestry.ADX.StanForD`), each with one
test project

**Performance Goals**: memory bounded by open collections × block size; reading waits on each block put
(C3, R6)

**Constraints**: no Azure.Core, Azure.Storage.Blobs, Azure.Identity or Kusto in the packages (A1); no
network in tests (A3); nothing committed before a document is read completely (FR-009)

**Scale/Scope**: about 1,000 lines of source, 1,500 of tests, two READMEs

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Rule | How this plan meets it | Pre | Post |
|---|---|---|---|
| C0 Built on the SDK's own pieces | Observer factories (R7), bounded writers and JSON Lines (R6), Forestry.Core's pipeline (R2) | Pass | Pass |
| C1 Blob Storage only | Put Block and Put Block List only; no ADX endpoint (R3) | Pass | Pass |
| C2 Layout is ADX's design | One partition per collection; paths and names from the blob definition, i.e. from telemetries and the upload options; README with the external table (R8, R9, R15) | Pass | Pass |
| C3 Bounded memory | Blocks leave as written; awaited puts; performance test (R6, R13) | Pass | Pass |
| C4 Portable concepts | Counterparts in the data model | Pass | Pass |
| C5 Test-first | Shells per story, reviewed before code | Pass | Pass |
| C6 Design ownership | Every decision agreed by the developer at the plan review, R3, R7 and R11 included | Pass | Pass |
| D0 Public documentation | READMEs per R15, examples as tests, XML docs | Pass | Pass |
| S0 Credentials out of sight | `AuthenticationTokenProvider`; nothing written with URLs' queries or headers; test (R2, R12) | Pass | Pass |
| A0 Target frameworks | `$(RequiredTargetFrameworks)` | Pass | Pass |
| A1 References | As R1; Azure.Identity in tests only | Pass | Pass |
| A2 Shared engineering | Directory.Build.props, CPM, CI entry (R14) | Pass | Pass |
| A3 Tests | Arrange/Act/Assert, fake storage, performance trait (R13) | Pass | Pass |
| A4 No real documents | Masked samples only (R13) | Pass | Pass |

No violations; Complexity Tracking is empty.

## Project Structure

### Documentation (this feature)

```text
sdk/azure/Forestry.ADX/specs/001-blob-collections/
├── spec.md
├── plan.md              # this file
├── research.md          # R1-R15 and R17; R16 (blob sizes) and R18 (manifest) recorded for later
├── data-model.md        # public types, what they build on, counterparts
├── quickstart.md        # how to validate the feature
├── contracts/
│   └── public-api.md    # both packages' public surface
├── checklists/
│   └── requirements.md
└── tasks.md             # /speckit-tasks
```

### Source Code

```text
sdk/azure/Forestry.ADX/
├── README.md                              # rewritten (R15)
├── src/
│   ├── AzureDataExplorerClient.cs         # constructor, pipeline, UploadAsync (R2, R7)
│   ├── AzureDataExplorerClientOptions.cs  # ClientPipelineOptions + Uploads (R10)
│   ├── UploadOptions.cs                   # deserialize/serialize options, blob definition factory, sizes (R10)
│   ├── BlobDefinition.cs                      # BlobDefinition, BlobPartition (R8)
│   ├── UploadResult.cs                    # UploadResult, UploadedBlob, UploadResponseType (R11)
│   ├── EmptyPipelineResponse.cs          # when nothing was sent (R11)
│   ├── ObservedDeserialization.cs        # deserialize options of one upload at a time (R7)
│   ├── TelemetryObserver.cs              # R6
│   ├── TelemetryBlob.cs                  # buffer, gzip member per block, range (R5, R6)
│   ├── TelemetryBlockOperations.cs       # Put Block, Put Block List (R3, R4)
│   └── BlobNames.cs                      # full names, allowed characters (R8)
└── test/
    ├── Fixtures/FakeBlobStorage.cs, FakeTokenProvider.cs, TestReading.cs, TestDocuments.cs, TestBlobDefinition.cs
    ├── UploadTests.cs                     # US1
    ├── BlobDefinitionTests.cs                     # US2
    ├── BlockTests.cs                      # US3
    ├── IdentityTests.cs                   # US4
    ├── CredentialTests.cs                 # US1, S0
    ├── PerformanceTests.cs                # C3
    └── ReadmeTests.cs                     # US6

sdk/azure/Forestry.ADX.StanForD/             # new (R14)
├── README.md, CHANGELOG.md, Directory.Build.props, Forestry.ADX.StanForD.slnx
├── src/
│   ├── Forestry.ADX.StanForD.csproj
│   ├── HarvestingUpload.cs                # AddHarvesting, UploadHarvestingAsync, the preset (R10)
│   └── HarvestingBlobDefinition.cs                # paths cached per contract (R9)
└── test/
    ├── HarvestingUploadTests.cs           # US5 over masked samples
    ├── PerformanceTests.cs
    └── ReadmeTests.cs

eng/packaging/Directory.Packages.props     # + Azure.Identity (tests only)
.github/workflows/ci.yml                   # + build-test (Forestry.ADX.StanForD)
README.md                                  # package table: Forestry.ADX.StanForD
```

**Structure Decision**: Forestry.ADX keeps the folder set up in `3786291`; the bridge sits beside it in
`sdk/azure/`, so the ADX silo's spec-kit covers both (constitution 1.1.0).

## Complexity Tracking

None.
