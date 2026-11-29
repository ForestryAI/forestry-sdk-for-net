# Implementation Plan: Identity options, alphabets, README and tests

**Branch**: `raindrop-001-identity-options` | **Date**: 2026-11-29 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/001-identity-options/spec.md` (#159)

## Summary

Replace Raindrop's `Profile` and static `Identity.NewIdentity` with `IdentityOptions` (a developer's
choices, locked on first use) and an `IdentityFactory` per kind of identity and node, with a
replaceable `TimeProvider`. Suffixes are written in one of four alphabets (`Crockford`, the default;
`Full`; `Digits`; `Letters`), most significant character first, so text sorts by creation. Time counts
from an epoch and generating stops at the lifetime's end instead of wrapping. Refusals explain the
arithmetic, prefix and separator first. The README is rewritten and the tests are split by area into
partial files. First real use: 8-digit masked contract numbers for #155 ([research](research.md)).

## Technical Context

**Language/Version**: C# on .NET 10 (`net10.0`, the SDK's `RequiredTargetFrameworks`)

**Primary Dependencies**: none beyond the base library (`System.TimeProvider`, `UInt128`,
`System.Security.Cryptography.RandomNumberGenerator`, `EventSource`); tests: xUnit,
Microsoft.Extensions.Options and DependencyInjection (existing), Microsoft.Extensions.Configuration
Binder and in-memory source (new, tests only, R13), Microsoft.ServiceFabric (existing example)

**Storage**: N/A

**Testing**: xUnit, `dotnet test` on `Forestry.Raindrop.slnx`; performance tests with trait
`Category=Performance` through `Performance.runsettings` (R14, R15)

**Target Platform**: any .NET 10 host (services on clusters, console tools such as #155's masking)

**Project Type**: library (`sdk/raindrop/Forestry.Raindrop/src`), one test project

**Performance Goals**: Crockford identities created, written, read and compared no slower than today
(baseline recorded first, R15); creating allocates only the text; comparing and hashing allocate
nothing (C4, SC-005)

**Constraints**: no duplicates (C0, S0), creation order kept in value and text (C1), at most 128 bits
per suffix, no external resources

**Scale/Scope**: about 700 lines of source rewritten, 750 lines of tests replaced; 1 million identities
per alphabet in the uniqueness tests (SC-001)

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Rule | How this plan meets it | Pre | Post |
|---|---|---|---|
| C0 Unique without external resources | Time, node and counter in every identity; uniqueness tests per alphabet across nodes and threads (R4, R14) | Pass | Pass |
| C1 Ordered by time | Time most significant, counter before filler, text most significant first (R3, R4) | Pass | Pass |
| C2 Options decide, the layout follows | `IdentityOptions` public, `IdentityLayout` internal; refusal at lock, never wrapping (R7, R8, R5) | Pass | Pass |
| C3 One alphabet per identity | One codec per identity, round trips per alphabet, Crockford default (R2, R3) | Pass | Pass |
| C4 Cheap identities | Value type, `string.Create`, no allocation comparing; performance tests against a recorded baseline (R11, R15) | Pass | Pass |
| C5 Test-first | Test shells per story, split into partial files, reviewed before code (R14) | Pass | Pass |
| C6 Design ownership | Research decisions are proposals until the developer confirms them at the plan review | Pass | Pass |
| D0 Public documentation | README per FR-020, ARCHITECTURE, XML docs (R16) | Pass | Pass |
| S0 No silent duplicates | Waiting on a full counter, `max(now, last)` on a backwards clock, refusal past the lifetime (R5, R6) | Pass | Pass |
| A0 Target frameworks | `$(RequiredTargetFrameworks)` unchanged | Pass | Pass |
| A1 No dependencies | `TimeProvider` is in the base library; configuration packages in the tests only (R13) | Pass | Pass |
| A2 Shared engineering | Existing `Directory.Build.props`; central package versions for the new test packages | Pass | Pass |
| A3 Tests labelled, performance trait | `// Arrange`, `// Act`, `// Assert`; runsettings as the other silos (R14) | Pass | Pass |
| G0 Spec-kit is the truth | Spec FR-001 reworded "per second" with R6 | Pass | Pass |

No violations; Complexity Tracking is empty.

## Project Structure

### Documentation (this feature)

```text
specs/001-identity-options/
├── plan.md              # This file
├── research.md          # R1-R16
├── data-model.md        # Options, layout, factory state, identity
├── quickstart.md        # Validation scenarios
├── contracts/
│   └── public-api.md    # The public surface, added and removed
├── checklists/
│   └── requirements.md
└── tasks.md             # /speckit-tasks
```

### Source Code

```text
sdk/raindrop/Forestry.Raindrop/
├── README.md                        # rewritten (FR-020)
├── ARCHITECTURE.md                  # new (R16)
├── CHANGELOG.md                     # breaking changes, 1.0.0-beta.3
├── src/
│   ├── Identity.cs                  # the value: fields, equality, comparison, hashing
│   ├── Identity.Text.cs             # ToString, Parse, TryParse, GetNode
│   ├── Identity.EventSource.cs      # creation-rate overflow event (lifetime overflow removed)
│   ├── IdentityAlphabet.cs          # public enum
│   ├── IdentityAlphabets.cs         # internal codecs: characters, base, bits, write and read (R2, R3)
│   ├── IdentityOptions.cs           # public options, locking, validation (R7, R10)
│   ├── IdentityLayout.cs            # internal layout and its arithmetic (R8)
│   ├── IdentityFactory.cs         # state, time, waiting, packing (R4-R6)
│   ├── Messages.cs                  # refusal and format messages (R9)
│   ├── Profile.cs                   # removed
│   ├── Identity.Suffix.cs           # removed (into IdentityFactory)
│   └── Identity.Clock.cs            # removed (TimeProvider)
└── test/
    ├── Forestry.Raindrop.Tests.runsettings   # new: leaves performance out
    ├── Performance.runsettings               # new: performance only
    ├── Identity.Options.Tests.cs                   # partial class IdentityTests, by area (R14)
    ├── Identity.Factory.Tests.cs
    ├── Identity.Alphabets.Tests.cs
    ├── Identity.Text.Tests.cs
    ├── Identity.Values.Tests.cs
    ├── Identity.Services.Tests.cs
    ├── Identity.Performance.Tests.cs
    ├── Fixtures/ManualTimeProvider.cs
    ├── FakeOptionsFactory.cs                 # kept, moved into Fixtures/
    ├── ServiceFabric.Node.cs                 # kept, moved into Fixtures/
    └── IdentityTests.cs                      # removed (split by area)
```

Also: `.github/workflows/ci.yml` gets Raindrop in the performance matrix;
`eng/packaging/Directory.Packages.props` gets the configuration test packages.

**Structure Decision**: the existing single library and test project; source files by type, test files
by area as partials of one class (developer, 2026-11-29).

## Complexity Tracking

None.
