# Implementation Plan: Masked StanForD samples

**Branch**: `stanford-002-masked-samples` | **Date**: 2026-11-29 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/002-masked-samples/spec.md` (#155)

## Summary

A `samples/` folder with `samples/stanford/`: a masking tool that reads real contracts from the
developer's staging folder and writes masked documents into `documents/<masked contract>/`, following
an allow-list of element rules and a local mapping that keeps masks consistent and repeatable; a
deny-list test that runs where the real values are; a Harvesting sample writing stems and logs as JSON
Lines up to a cap; and `RealDocuments` reading the committed samples so the real-document tests run in
CI ([research](research.md) R10-R21).

## Technical Context

**Language/Version**: C# on .NET 10 (`net10.0`)

**Primary Dependencies**: masking tool: `System.Xml.Linq`, Forestry.Raindrop 1.0.0-rc.1 from nuget.org
(R20); Harvesting sample: Forestry.StanForD, Forestry.Serialization.Xml and .JsonLines by project
reference; tests: xUnit

**Storage**: the staging folder on the developer's disk, with `mapping.json` at its top (outside the
repository, R11); fixed-depth folders, no recursive search (R11a); the
masked documents in `samples/stanford/documents/` (gzip, plus one plain XML per message and contract)

**Testing**: xUnit; masking unit tests over handwritten fragments; the deny-list test locally only
(R16); StanForD's real-document tests over the committed samples (R18)

**Target Platform**: the developer's machine for masking; any machine and CI for the samples' tests and
the Harvesting sample

**Project Type**: two console samples with tests, and a change to Forestry.StanForD's tests

**Performance Goals**: none beyond masking a contract in seconds

**Constraints**: S1 (no real document or value committed); FR-014 (an element without a rule refuses
the document); SC-006 (a few megabytes)

**Scale/Scope**: two contracts to start (about 47 Harvesting, 35 Forwarding and 2 quality-control
documents); about 60 element rules

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.* Constitution 1.1.0.

| Rule | How this plan meets it | Pre | Post |
|---|---|---|---|
| C0-C5 | Unchanged: the package's telemetries and policies are not touched; masking keeps every measurement | Pass | Pass |
| C6 Test-first | Shells for masking, the deny list, `RealDocuments` and the sample, reviewed before code (R17) | Pass | Pass |
| C7 Design ownership | R10-R21 proposals until confirmed; the developer picks the contracts (R21) and reviews every sample | Pass | Pass |
| D0 Public documentation | `samples/README.md`, `samples/stanford/README.md`, StanForD and SDK READMEs (FR-023) | Pass | Pass |
| S0 No silently wrong values | Kept values are copied byte for byte; tests compare stems and logs with the originals' (SC-004) | Pass | Pass |
| S1 No identifying data committed | Masked outside the repository (R11); allow-list rules (R12); deny-list test (R16); the developer's review | Pass | Pass |
| A0 Target frameworks | `net10.0` | Pass | Pass |
| A1 References | The package's references unchanged; samples reference Raindrop (nuget.org) and JsonLines (R20) | Pass | Pass |
| A2 Schemas | Only elements the V4p1 schemas mark optional may be trimmed (FR-022) | Pass | Pass |
| A3 Shared engineering | Samples named `Forestry.*`, importing the root props (R10); CI through `build-test.yml` (R18) | Pass | Pass |
| A4 Tests | Fragments for unit tests; real-shaped documents from `samples/stanford/documents/` (R18) | Pass | Pass |

No violations.

## Project Structure

### Documentation (this feature)

```text
specs/002-masked-samples/
├── plan.md
├── research.md          # R10-R21
├── data-model.md        # rules, mapping, transform, samples layout
├── quickstart.md
├── contracts/
│   ├── masking-tool.md        # command line, rules file, outputs, refusals
│   └── harvesting-sample.md   # command line and outputs
└── tasks.md
```

### Source

```text
samples/                                   # R10
├── README.md
├── Directory.Build.props
└── stanford/
    ├── README.md
    ├── Forestry.Samples.StanForD.slnx
    ├── documents/                         # masked, by masked contract number
    ├── masking/{src, test}
    └── harvesting/{src, test}
sdk/stanford/Forestry.StanForD/
├── test/RealDocuments.cs                  # reads the samples when STANFORD_HPR_FOLDER is not set (R18)
└── README.md                              # points to the samples (FR-023)
.github/workflows/ci.yml                   # build-test for the samples' solution (R18)
eng/packaging/Directory.Packages.props     # Forestry.Raindrop 1.0.0-rc.1 (R20)
README.md                                  # points to the samples (FR-023)
.gitignore                                 # samples/stanford/harvesting/out/
```

**Structure Decision**: samples are their own projects outside `sdk/`, built like packages but never
packed; this silo owns them (constitution Scope).

## Complexity Tracking

None.
