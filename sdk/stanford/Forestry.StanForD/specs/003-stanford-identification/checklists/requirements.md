# Specification Quality Checklist: Forestry.StanForD.Harvesting, identified by StanForD's keys

**Purpose**: Validate specification completeness and quality before proceeding to planning
**Created**: 2026-12-07
**Feature**: [spec.md](../spec.md)

## Content Quality

- [x] No implementation details (languages, frameworks, APIs)
- [x] Focused on user value and business needs
- [x] Written for non-technical stakeholders
- [x] All mandatory sections completed

## Requirement Completeness

- [x] No [NEEDS CLARIFICATION] markers remain
- [x] Requirements are testable and unambiguous
- [x] Success criteria are measurable
- [x] Success criteria are technology-agnostic (no implementation details)
- [x] All acceptance scenarios are defined
- [x] Edge cases are identified
- [x] Scope is clearly bounded
- [x] Dependencies and assumptions identified

## Feature Readiness

- [x] All functional requirements have clear acceptance criteria
- [x] User scenarios cover primary flows
- [x] Feature meets measurable outcomes defined in Success Criteria
- [x] No implementation details leak into specification

## Notes

- All markers answered 2026-12-07 (Clarifications): the keys and their delimiter (`#`, changed to `_` 2026-12-08),
  what a `Log` carries, and the move to Forestry.StanForD.Harvesting as part of this spec.
- Corrected 2026-12-08 (Clarifications): Forestry.StanForD expresses the intent and offers the identification
  abstraction (FR-014); Forestry.StanForD.Harvesting constructs stem and log `Id`s; dimensions carry no `Id` (FR-003),
  so C1 covers metrics only (FR-015). The Input is kept verbatim.
- Added 2026-12-08: `Metric` base class with a required `Id` (FR-016); "telemetry" explained as mechanical, context-only
  entities extend `Telemetry` directly (FR-017). Whether C#'s `required` fits deserialization's construction of
  telemetries is a plan question.
- Added 2026-12-08: machine key policy in Forestry.StanForD, fail by default, ignore by default in
  Forestry.StanForD.Harvesting (FR-018); warnings as .NET diagnostics, as the Azure SDK does (FR-019); user ids stay
  unchecked strings (FR-020). The diagnostics mechanism is a plan question.
- Added 2026-12-08: no creation time limits, creation date stays required (FR-021); contract number a string, optional
  in Forestry.StanForD.Harvesting, required by Forestry.ADX.StanForD (FR-022).
- Added 2026-12-08: Skogforsk's answer (GUID expected, manufacturers believed to follow it) beside the samples
  (one manufacturer's control systems write 18 digits); defaults unchanged.
- Added 2026-12-08: the key's form follows the control system, not the manufacturer StanForD names; contract number
  policy (fail, warn, ignore; warn by default) in FR-022. Forestry.ADX.StanForD keeps the contract
  as a required partition (option (a)), digits only, nothing encoded (FR-023, 2026-12-08); READMEs highlight where
  StanForD's documentation falls short (FR-024).
- Member names (`MachineKey`, `Id`, `UniqueStems()`) appear because they are the package's public vocabulary and the
  feature itself, as in specs 001 and 002 of this silo; no code structure is prescribed.
- FR-009 changes Forestry.ADX.StanForD's script, outside this silo's scope; it is kept here so `Id` and the functions
  change together.
- 2026-12-09: FR-014's parameter is *keys* again (StanForD identifies metrics by keys, numbers), typed `int` as the
  key members, though StanForD's `KeyType` is `xsd:unsignedLong` (2.1 billion stems is beyond a machine's lifetime;
  the reason is documented, FR-024, as no policy sees a value that fails conversion). The schema allows `_` in user
  ids and puts no limit on `MachineKey`; a Clarification and an edge case explain why `_` stays safe for StanForD's
  `Id`. A converter per member, which could fail with the reason, is a backlog item for Forestry.Serialization (#197).
- 2026-12-10: implemented (T001-T066); `quickstart.md` validated (T067): scenarios 1-10 and 12-13 by the tests and
  R36, scenario 11 by `KustoTests` and, 2026-12-11, on a real cluster (T062); the documentation check passed.
