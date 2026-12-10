# Implementation Plan: Forestry.StanForD.Harvesting, identified by StanForD's keys

**Branch**: `stanford-003-identification` | **Date**: 2026-12-08 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/003-stanford-identification/spec.md` (#188)

## Summary

Split Harvesting out of Forestry.StanForD into a new package, Forestry.StanForD.Harvesting, and make identification
StanForD's: Forestry.StanForD keeps what every production message shares (the machine, the common definitions and their
parts) and gains the tools a message package builds on: an abstract `Metric` with a required `Id`, an
`Identification.Create` joining a machine reference and its keys with `_`, public context lookups, and two checks with a
fail/warn/ignore setting (machine key a GUID, object with a contract number) whose warnings are `EventSource` events.
Forestry.StanForD.Harvesting moves the stems, logs, header, their policies and `AddHarvesting`, constructs
`{MachineKey}_{StemKey}` and `{MachineKey}_{StemKey}_{LogKey}`, and copies `MachineKey` and `MachineOwnerID` onto both,
and gives the stem the tree's position when felled (the attachment center's coordinates, R37).
Definitions lose `Id`. Forestry.ADX.StanForD groups by named columns and requires a contract made of digits, so nothing
in a path is encoded. The READMEs highlight where StanForD's documentation falls short. Constitution 2.0.0
([research](research.md) R23-R37).

## Technical Context

**Language/Version**: C# (`LangVersion` latest; `params ReadOnlySpan<int>` and `required`), .NET 10 (`net10.0`)

**Primary Dependencies**: Forestry.Serialization and Forestry.Serialization.Xml (project references);
`System.Diagnostics.Tracing.EventSource` (base class library); tests: xUnit

**Storage**: N/A in the packages; Forestry.ADX.StanForD writes JSON Lines blobs partitioned by day and contract

**Testing**: xUnit; fragments per test; the committed masked samples (or `STANFORD_HPR_FOLDER`) for end-to-end and
sample-wide counts; an `EventListener` for diagnostics; `KustoTests` for the script; Forestry.ADX.StanForD's
performance test for SC-005 (R36)

**Target Platform**: any .NET 10 platform; CI on GitHub Actions

**Project Type**: two libraries (one new), plus changes to a bridge library, samples and CI

**Performance Goals**: deserialization time per stem unchanged within the performance test's margin (SC-005)

**Constraints**: C5 (no state growing with stems); S0 (keys as written, never reformatted); A1 (no third-party
packages); nothing released, so breaking changes are allowed (spec Assumptions)

**Scale/Scope**: about 35 files move; 246 local Harvesting documents, 35,605 stems; 4 new public types in
Forestry.StanForD

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.* Constitution 1.1.0, amended to 2.0.0 by
this spec (R33).

| Rule | How this plan meets it | Pre | Post |
|---|---|---|---|
| C0 Flat telemetries | New members are strings; `Metric.Id` is a string; no nesting | Pass | Pass |
| C1 Every telemetry identified | Amended to metrics (FR-015): `Stem` and `Log` extend `Metric`; definitions lose `Id` (R27); tests over two machines with equal keys | Amend | Pass |
| C2 Every telemetry timestamped | Unchanged: `HarvestingCreationTime` from the header | Pass | Pass |
| C3 Members serve query groups | `MachineKey` (StanForD's and papiNet's interpretations), `MachineOwnerID` (papiNet's `AssignedByMachineOwnerID`) | Pass | Pass |
| C4 Interpretation as policies | Identification, the machine key and contract checks are policies; no XML read in `src/` | Pass | Pass |
| C5 Size affects only time | Checks once per machine and object (R28, R29); `Identification.Create` one allocation (R25); performance test (R36) | Pass | Pass |
| C6 Test-first | Shells per assertion row in both test projects, reviewed before code (R35) | Pass | Pass |
| C7 Design ownership | R23-R36 are proposals; R32 decided by the developer (digits only) | Pass | Pass |
| D0 Public documentation | READMEs, ARCHITECTURE, doc comments (FR-007, FR-008, FR-017); StanForD's documentation gaps (FR-024) | Pass | Pass |
| S0 No silently wrong values | Keys and contracts used as written; reactions explicit; nothing guessed | Pass | Pass |
| S1 No identifying data committed | No new samples; diagnostic payloads carry no document values (R30) | Pass | Pass |
| A0 Target frameworks | `$(RequiredTargetFrameworks)` | Pass | Pass |
| A1 References | Amended: Harvesting references Forestry.StanForD; `EventSource` is in the BCL | Amend | Pass |
| A2 Schemas | Occurrences checked in the V4p1 schemas (R28, R29) | Pass | Pass |
| A3 Shared engineering | New package imports the shared props; CI entry in `build-test` (R34) | Pass | Pass |
| A4 Tests | Fragments; masked samples for end-to-end; performance gate (R36) | Pass | Pass |

"Amend" is the spec's own MAJOR amendment (FR-013, FR-015; C1 redefined), agreed in the spec, not a violation.

## Project Structure

### Documentation (this feature)

```text
specs/003-stanford-identification/
├── plan.md              # This file
├── research.md          # R23-R37
├── data-model.md        # members added, removed, moved
├── quickstart.md        # validation scenarios
├── contracts/
│   ├── public-api.md    # Forestry.StanForD and Forestry.StanForD.Harvesting
│   ├── diagnostics.md   # the Forestry-StanForD event source
│   └── adx-stanford.md  # Forestry.ADX.StanForD's script and blob definition
├── checklists/requirements.md
└── tasks.md             # /speckit-tasks
```

### Source Code (repository root)

```text
sdk/stanford/Forestry.StanForD/                 stays: shared dimensions and the tools
├── src/
│   ├── Metric.cs                               new (R26)
│   ├── Identification.cs                       rewritten (R25)
│   ├── PolicyReaction.cs                       new (R31)
│   ├── StanForDOptions.cs                      new (R31)
│   ├── StanForDOptionsExtensions.cs            new: AddStanForD (R24)
│   ├── StanForDContext.cs                      public lookups, from Policies/Harvesting.cs (R24)
│   ├── Diagnostics/StanForDEventSource.cs      new (R30)
│   ├── Dimensions/                             Machine (+ MachineKey, MachineOwnerID); definitions (- Id)
│   ├── Parts/DefinitionParts.cs
│   ├── Policies/                               CommonDefinitionPolicy, MachinePolicy, MachineKeyPolicy (new),
│   │                                           ObjectDefinitionPolicy (new), DefinitionPartPolicies
│   ├── Converters/, StanForDCategoryAttribute.cs
└── test/                                       StanForDEnumTests + new tests (R35)

sdk/stanford/Forestry.StanForD.Harvesting/      new package (R34)
├── src/                                        Stem, Log, HarvestedProductionHeader, stem and log parts, enums,
│                                               their policies, HarvestingOptions (AddHarvesting)
└── test/                                       moved tests, fixtures, fragments (R35)

sdk/azure/Forestry.ADX.StanForD/                  references Harvesting; script, blob definition (R32)
samples/stanford/{harvesting,masking}/          reference Harvesting
.github/workflows/ci.yml                        one build-test entry (R34)
```

**Structure Decision**: two packages in one silo, `sdk/stanford/`, each with its own `src/`, `test/` and `.slnx`, as
the other packages of the SDK; the silo's spec-kit setup stays in Forestry.StanForD (spec Assumptions).

## Order of work (for tasks)

1. Constitution 2.0.0 (R33).
2. US1: create the package and move the files with no behaviour change; every test green through the new package;
   users switched (FR-010, FR-012).
3. Forestry.StanForD's tools: `Metric`, `Identification.Create`, `StanForDContext`, `AddStanForD`, `PolicyReaction`,
   options, event source.
4. US2 and US3: `MachineKey`, `MachineOwnerID`, the new `Id`, definitions without `Id`, the two checks.
5. US4: Forestry.ADX.StanForD's script and blob definition.
6. READMEs, ARCHITECTURE, doc comments; performance gate; quickstart validated.

## Settled at plan review (2026-12-08)

- **R32**: Forestry.ADX.StanForD holds the contract to digits; nothing in a path is encoded.
- **R28**: the `MachineOwnerID` edge case reworded: required by the schema, but not checked.
- **R30**: the event source is named `Forestry-StanForD`.

## Complexity Tracking

No violations: the two "Amend" rows are the spec's agreed amendment.
