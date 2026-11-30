# Implementation Plan: Forestry.Core on System.ClientModel

**Branch**: `core-001-pipeline` | **Date**: 2026-11-30 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/001-client-pipeline/spec.md` (#171)

**Status**: Agreed by the developer (2026-11-30), including R6 (no retry when `Retry-After` exceeds the maximum delay)

## Summary

Delete Forestry.Core's own pipeline (about 2,000 lines in conversation terms) and reference
System.ClientModel 1.17.0. What remains is three Forestry pieces: `ForestryClientPipeline.Create`, which
clones the client's options, sets `ForestryRetryPolicy` when they set no retry policy (working around
#64378, where `ClientRetryPolicy.Default` retries without delay) and adds System.ClientModel's
`UserAgentPolicy` with the client's assembly; `ForestryRetryPolicy`, a `ClientRetryPolicy` with jitter, a
maximum delay and a `TimeProvider`; and `ActionPipelinePolicy`, a pipeline policy from a delegate. The
README explains why Forestry builds on System.ClientModel and how pipeline policies are used, every
example a test; Forestry.Core joins the release workflow for the preview feed ([research](research.md)).

## Technical Context

**Language/Version**: C# on .NET 10 (`net10.0`, the SDK's `RequiredTargetFrameworks`)

**Primary Dependencies**: System.ClientModel 1.17.0 (new; brings `System.Memory.Data`, which
Forestry.Core no longer references itself) (R1); tests: xUnit (existing),
Microsoft.Extensions.TimeProvider.Testing (new, tests only) (R8)

**Storage**: N/A

**Testing**: xUnit, `dotnet test` on `Forestry.Core.slnx`; a scripted `HttpMessageHandler` behind
`HttpClientPipelineTransport` and `FakeTimeProvider`, no network (R8)

**Target Platform**: any .NET 10 host running a Forestry client (first: the ADX client)

**Project Type**: library (`sdk/core/Forestry.Core/src`), one test project

**Performance Goals**: no measurable cost over System.ClientModel's pipeline (one clone of the options
per pipeline; one extra policy per call); the default test run under 10 seconds (SC-005)

**Constraints**: never change the client's options (R3); never re-implement a System.ClientModel type
(C0); no network or real waiting in tests (A3), except the gap test's milliseconds (R3)

**Scale/Scope**: about 2,000 lines of source and 700 lines of tests removed; about 200 lines of source
and 400 of tests added; four other READMEs reworded (R10)

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Rule | How this plan meets it | Pre | Post |
|---|---|---|---|
| C0 Built on System.ClientModel | Pipeline, options, transport, retry base, `UserAgentPolicy`, content and results are System.ClientModel's; three Forestry types, each with a stated gap (R2, data model) | Pass | Pass |
| C1 Portable concepts | Each Forestry type's Java (`io.clientcore:core`) and Python (`corehttp`) counterpart named in the data model | Pass | Pass |
| C2 Upstream gaps in the open | #64378 worked around with a link, a README entry and a gap test that fails once fixed; other gaps listed (R3, R11) | Pass | Pass |
| C3 Safe retries by default | `ForestryRetryPolicy`: growing delay with jitter, capped, `Retry-After` honoured or the call ended, cancellation, content always resendable through `BinaryContent` (R6) | Pass | Pass |
| C4 Test-first | Test shells per story, reviewed before code; the gap test first | Pass | Pass |
| C5 Design ownership | Research decisions are proposals until the developer confirms them at the plan review; R6's rule for long `Retry-After` flagged | Pass | Pass |
| D0 Public documentation | README per R11, every example in `ReadmeTests`; XML docs on the three types | Pass | Pass |
| S0 Credentials stay out of sight | Forestry's policies write nothing; `ActionPipelinePolicy` rethrows the action's exception unchanged; a test with `Authorization` and a SAS `sig` checks exception messages (R7) | Pass | Pass |
| A0 Target frameworks | `$(RequiredTargetFrameworks)` unchanged | Pass | Pass |
| A1 References | System.ClientModel only; `System.Memory.Data` reference removed (R1) | Pass | Pass |
| A2 Shared engineering | Versions in `eng/packaging/Directory.Packages.props`; release workflow edited under the eng constitution (R12) | Pass | Pass |
| A3 Tests | Arrange/Act/Assert, scripted handler, fake time (R8) | Pass | Pass |

No violations; Complexity Tracking is empty.

## Project Structure

### Documentation (this feature)

```text
sdk/core/Forestry.Core/specs/001-client-pipeline/
├── spec.md
├── plan.md              # this file
├── research.md          # R1-R14
├── data-model.md        # the three Forestry types and what they build on
├── quickstart.md        # how to validate the feature
├── contracts/
│   └── public-api.md    # Forestry.Core's public surface after this spec
├── checklists/
│   └── requirements.md
└── tasks.md             # /speckit-tasks
```

### Source Code

```text
sdk/core/Forestry.Core/
├── README.md                          # rewritten (R11)
├── CHANGELOG.md                       # 1.0.0-beta.2 (Unreleased): removals and replacements (R12)
├── Directory.Build.props              # IsShippingLibrary (R12)
├── src/
│   ├── Forestry.Core.csproj           # System.ClientModel; description; 1.0.0-beta.2 (R9)
│   ├── ForestryClientPipeline.cs      # new (R4)
│   ├── ForestryRetryPolicy.cs         # new (R6)
│   ├── ActionPipelinePolicy.cs        # new (R7)
│   └── (every other file deleted)     # the old pipeline (R9)
└── test/
    ├── Forestry.Core.Tests.csproj     # + Microsoft.Extensions.TimeProvider.Testing
    ├── ScriptedHandler.cs             # scripted HttpMessageHandler and its transport (R8)
    ├── SystemClientModelGapTests.cs   # #64378 shown in System.ClientModel itself (R3)
    ├── ForestryClientPipelineTests.cs # US1
    ├── ForestryRetryPolicyTests.cs    # US1, C3
    ├── PipelinePolicyTests.cs         # US2: positions, per call, ActionPipelinePolicy, S0
    ├── ReadmeTests.cs                 # every README example (US2, US3)
    └── (every other file deleted)

eng/packaging/Directory.Packages.props # + System.ClientModel 1.17.0, Microsoft.Extensions.TimeProvider.Testing
.github/workflows/ci.yml               # + Forestry.Core in the pack matrix (R12)
.github/workflows/release.yml          # + Forestry.Core (preview feed only) (R12)
README.md                              # Big data clients and the package table reworded (R10)
sdk/stanford/Forestry.StanForD.Harvesting/README.md, sdk/parquet/Forestry.Parquet/README.md,
sdk/biometria/README.md                # "directive" -> "pipeline policy" (R10)
```

**Structure Decision**: the existing package folder; the source shrinks to three files and the tests are
split by what they cover. Nothing else in the SDK references Forestry.Core (R9).

## Complexity Tracking

None.
