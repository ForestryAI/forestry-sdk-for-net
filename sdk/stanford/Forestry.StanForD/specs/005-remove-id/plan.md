# Implementation Plan: Metrics without an `Id`

**Branch**: `stanford-005-remove-id` | **Date**: 2026-12-29 | **Spec**: [spec.md](spec.md)

**Status**: Agreed by the developer, 2026-12-29

**Input**: Feature specification from `specs/005-remove-id/spec.md` (no issue yet)

## Summary

`Id` is removed from every metric, with everything that only builds it: `MetricIdentification` in both message packages
and `Identification` in Forestry.StanForD. Reading gives members and asks for no interpretation. Choosing one when
writing sets only the writing side, so it no longer replaces the user's reading options. What is stored and what is left
out as duplicates stays the same, which a baseline over all masked documents shows ([research](research.md) R54-R62).

## Technical Context

**Language/Version**: C# (`LangVersion` latest), the SDK's supported target frameworks (`net10.0`)

**Primary Dependencies**: unchanged

**Storage**: Azure Blob Storage through Forestry.ADX: one column fewer in the stored files; manifests unchanged

**Testing**: xUnit; the committed masked samples; [baseline.cs](baseline.cs) over all masked documents, locally

**Target Platform**: any the target frameworks support; CI on GitHub Actions

**Project Type**: changes to four released libraries, two samples and documentation

**Performance Goals**: reading takes no longer per metric (SC-005)

**Constraints**: every other member and every manifest entry unchanged (FR-004, FR-009)

**Scale/Scope**: 4 metrics; about 40 files, half of them tests; mostly removals

## Constitution Check

*GATE: passed before Phase 0, checked again after Phase 1.* Constitution 4.0.0, amended with this spec.

| Rule | How this plan meets it | Pre | Post |
|---|---|---|---|
| C0 Flat telemetries | Nothing added | Pass | Pass |
| C1 Every metric can be identified | Members kept, `Id` gone, no interpretation chosen while reading | Pass | Pass |
| C2 Every telemetry timestamped | Unchanged | Pass | Pass |
| C3 Members serve query groups | Removes the member that served none | Pass | Pass |
| C4 StanForD's rules as policies | The policies that set `Id` go; the others stay | Pass | Pass |
| C5 Size affects only time | Nothing new kept | Pass | Pass |
| C6 Test-first | New tests as shells, reviewed before code (R60) | Pass | Pass |
| C7 Design ownership | The plan agreed by the developer, 2026-12-29 | Pass | Pass |
| D0 Public documentation | READMEs, ARCHITECTURE and doc comments name the members | Pass | Pass |
| S0 No silently wrong values | A missing machine key still fails (R54) | Pass | Pass |
| S1 No identifying data committed | Masked samples only | Pass | Pass |
| A0-A3 Targets, references, schemas, engineering | Unchanged | Pass | Pass |
| A4 Tests | Fragments, masked samples, `Category=Performance` | Pass | Pass |

Forestry.ADX's constitution holds too: only its README and a code comment change there.

## Project Structure

### Documentation (this feature)

```text
specs/005-remove-id/
├── spec.md, plan.md
├── research.md                    # R54-R62
├── data-model.md                  # which members identify each metric
├── contracts/public-api.md        # what is removed, and what users write instead
├── baseline.cs                    # the proof that nothing else changes (R56)
├── quickstart.md                  # validation scenarios
├── checklists/requirements.md
└── tasks.md                       # /speckit-tasks
```

### Source Code (repository root)

```text
sdk/stanford/Forestry.StanForD/
├── src/Metric.cs                              loses Id
├── src/Identification.cs                      removed
├── README.md, ARCHITECTURE.md, CHANGELOG.md   "Identification" rewritten around the members
└── test/

sdk/stanford/Forestry.StanForD.Harvesting/     the same in Forwarding
├── src/MetricIdentification.cs                removed
├── src/HarvestingOptions.cs                   the setting and the policies' registration go
├── src/Policies/*MetricIdentification.cs      removed (Forwarding's are inside its two policy files)
├── README.md, CHANGELOG.md
└── test/

sdk/azure/Forestry.ADX.StanForD/
├── src/{Harvesting,Forwarding}Identification.cs   the reading side goes; a delimiter of its own
├── src/{Harvesting,Forwarding}Upload.cs           UseIdentification sets only the writing side
├── kusto/{Harvesting,Forwarding}.kql              four tables without the Id column
├── README.md, CHANGELOG.md
└── test/

sdk/azure/Forestry.ADX/                        README example and one code comment
samples/stanford/                              forwarding sample, harvesting test, README
doc/Terms.md                                   two rows leave "Not changed yet"
```

**Structure Decision**: no new projects or files in `src/`.

## Order of work (for tasks)

`Id` goes last, so every step builds (R58). The stories therefore come in the opposite order to the spec.

1. **Test shells**, reviewed by the developer before any code.
2. **US2, writing**: `UseIdentification` sets only the writing side; Forestry.ADX.StanForD stops using `Identification`
   and `MetricIdentification`.
3. **US3, queries and examples**: Kusto tables, samples and READMEs name members.
4. **US1, reading**: `Id`, `MetricIdentification` and `Identification` are removed, and the tests compare members.
5. **Proof and paperwork**: the baseline again, documentation, change logs, `doc/Terms.md`, accepted breaking changes.

**Not here**: a release, and a run against real Azure. Both wait until ADX has moved onto the generic resource logic
(R61, R62).

## Risks

| Risk | What we do |
|---|---|
| A manifest entry changes unnoticed | The baseline's hashes (R56) and the existing tests of manifest contents |
| Someone upgrades only some of the packages | The change logs say the four go together (R61) |
| Someone needs one text per metric | The README shows how to join the members in one line |
| The Kusto scripts are not run on a cluster yet | The tests check the tables' columns against the metrics; the change only removes one. They are run with ADX's move (R62) |
| `main` is ahead of the released packages for a while | The change logs say Unreleased (R61) |

## Complexity Tracking

No violations.
