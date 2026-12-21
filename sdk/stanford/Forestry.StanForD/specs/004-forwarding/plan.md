# Implementation Plan: Forestry.StanForD.Forwarding, what lies at which landing

**Branch**: `stanford-004-forwarding` | **Date**: 2026-12-17 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/004-forwarding/spec.md` (no issue yet)

## Summary

A new package, Forestry.StanForD.Forwarding, reads StanForD's Forwarded Production documents (`fpr`) into two flat
metrics: `PartialLoad` (one delivery at one landing, on one trip, with everything a transporter needs copied onto it)
and `ObjectEnd` (forwarding on an object has ended). It is built on Forestry.StanForD as Harvesting is. Four types both
messages need move to Forestry.StanForD, identification accepts long keys, and missing numbers are `null`. A sample
prints what lies at each landing, and the masked samples are written again so that cut and forwarded wood can be
compared by `DeliveryInfo` and `ProductInfo`, which by Swedish use hold the assortment code ([research](research.md)
R39-R52).

## Technical Context

**Language/Version**: C# (`LangVersion` latest), the SDK's supported target frameworks (`net10.0`)

**Primary Dependencies**: Forestry.StanForD, and through it Forestry.Serialization and Forestry.Serialization.Xml
(project references); the sample also Forestry.Serialization.JsonLines; tests: xUnit

**Storage**: none in the package; the sample writes JSON Lines files

**Testing**: xUnit; a short fragment per test; the committed masked samples, or `STANFORD_FPR_FOLDER`, for whole
documents; a performance test for memory

**Target Platform**: any the target frameworks support; CI on GitHub Actions

**Project Type**: one new library, changes to two released as 1.0.0-rc.1, a sample, the masking tool, CI

**Performance Goals**: memory does not grow with loads (SC-007)

**Constraints**: C5; S0 (nothing guessed, missing told from 0); S1 (the new samples are reviewed before commit); A1 (no
third-party packages); Harvesting's `Id`s and values unchanged (SC-006)

**Scale/Scope**: 2 metrics with 47 and 12 members; 217 masked documents, the largest 88 KB

## Constitution Check

*GATE: passed before Phase 0, checked again after Phase 1.* Constitution 3.1.0, agreed with the spec.

| Rule | How this plan meets it | Pre | Post |
|---|---|---|---|
| C0 Flat telemetries | Single values only, some nullable | Pass | Pass |
| C1 Every metric identified | StanForD's keys, replaceable; the limit of `ObjectEnd`'s is documented (R52) | Pass | Pass |
| C2 Every telemetry timestamped | `UnloadingTime` or `EndDate`, and `ForwardingCreationTime` | Pass | Pass |
| C3 Members serve query groups | Each member traced to F1-F6 in the data model | Pass | Pass |
| C4 Interpretation as policies | Policies only; no XML read in `src/` | Pass | Pass |
| C5 Size affects only time | A load is kept only while read; definitions until the end (R45); performance test | Pass | Pass |
| C6 Test-first | Test shells per story, reviewed before code | Pass | Pass |
| C7 Design ownership | The plan agreed by the developer, 2026-12-18 | Pass | Pass |
| D0 Public documentation | README for the package; the silo's ARCHITECTURE covers it, as Harvesting. Members keep StanForD's names; a doc comment's `<summary>` says what StanForD says, its `<remarks>` how the Swedish market uses the field, with the source (FR-012) | Pass | Pass |
| S0 No silently wrong values | `null` for missing; unknown categories fail; what dates and keys cannot be trusted for is written down | Pass | Pass |
| S1 No identifying data committed | Masking runs outside the repository; a kept code is already public in the same contract's samples; the developer reviews | Pass | Pass |
| A0 Target frameworks | `$(RequiredTargetFrameworks)` | Pass | Pass |
| A1 References | Forwarding references Forestry.StanForD, never Harvesting (hence R43) | Pass | Pass |
| A2 Schemas | Members checked against V4p1 and all 217 documents | Pass | Pass |
| A3 Shared engineering | Shared props; entries in CI and release | Pass | Pass |
| A4 Tests | Fragments, masked samples, `Category=Performance` | Pass | Pass |

## Project Structure

### Documentation (this feature)

```text
specs/004-forwarding/
├── plan.md                        # this file
├── research.md                    # R39-R52
├── data-model.md                  # every member, its source and what it serves
├── quickstart.md                  # validation scenarios
├── contracts/
│   ├── public-api.md              # the new package, and what changes in Forestry.StanForD
│   └── forwarding-sample.md       # what the sample reads, writes and prints
├── checklists/requirements.md
└── tasks.md                       # /speckit-tasks
```

### Source Code (repository root)

```text
sdk/stanford/Forestry.StanForD/                    changed, ARCHITECTURE.md too
└── src/
    ├── UnmatchedOccurrence.cs                     moved here (R43)
    ├── CoordinateReferenceSystem.cs               moved here
    ├── Parts/CoordinateParts.cs                   Latitude, Longitude moved here, with their sign
    ├── Identification.cs                          + overload for long keys (R41)
    ├── Dimensions/ObjectDefinition.cs             + StartDate (R40)
    └── StanForDOptionsExtensions.cs               a second call fails at once (R44)

sdk/stanford/Forestry.StanForD.Harvesting/         the four types leave; nothing else changes

sdk/stanford/Forestry.StanForD.Forwarding/         new, laid out as Harvesting
├── src/
│   ├── Metrics/                                   PartialLoad, ObjectEnd
│   ├── Dimensions/                                ForwardedProduction, ForwardedProductionHeader, Load,
│   │                                              LocationDefinition, DeliveryDefinition
│   ├── Parts/                                     coordinates, estimation, density, volume, mass, items
│   ├── Policies/
│   ├── MetricIdentification.cs
│   └── ForwardingOptions.cs                       AddForwarding
├── test/
├── README.md, CHANGELOG.md
└── Forestry.StanForD.Forwarding.slnx

samples/stanford/
├── forwarding/{src,test}/                         new (contracts/forwarding-sample.md)
├── masking/                                       new rule for DeliveryInfo (R48)
├── transfers/                                     the table's README moves (FR-019)
└── documents/*/forwarding/                        written again, last, after review

.github/workflows/{ci,release}.yml                 the new package
```

**Structure Decision**: a package beside Harvesting, governed by the spec-kit setup in Forestry.StanForD (R39).

## Order of work (for tasks)

1. **Shared ground**: the four types move, long keys, `StartDate`, the second call fails. Harvesting's tests stay green
   through every step, and only the lists of public types change.
2. **US1, landings**: the package, `PartialLoad` with landing, delivery, object and volume, identification, writing.
   The first version worth using.
3. **US2, missing is missing**: `null` members, all categories, unknown ones.
4. **US3, finished**: `ObjectEnd`.
5. **US5, trips**: number, distance, operator. Small, and on the same metric, so before the sample.
6. **US4, the sample and the READMEs**.
7. **The masked samples**: the new masking rule, the run on the originals, the developer's review (R48).

Steps 1-6 need nothing from outside the repository. Step 7 needs the original documents. SC-005 and US4's third
scenario are met only then.

**Not here**: policies that read industry practice, such as assortment codes, road condition and contract numbers (P6 in
the spec). They add members of their own later, so nothing in this plan has to wait for them.

## Risks

| Risk | What we do |
|---|---|
| Six contracts do not show how others use StanForD | Unknown categories fail loudly; the README lists the open questions and asks readers |
| A machine uses object key 1 on two contracts | Copies of `ObjectEnd` are removed by `Id` and contract (R52); a test shows it |
| A document has more than 100 definitions | Reading fails, naming the setting to raise (R45) |
| Both StanForD packages change after rc.1 | A new release candidate of both, and the changelogs say what moved |

## Complexity Tracking

No violations.
