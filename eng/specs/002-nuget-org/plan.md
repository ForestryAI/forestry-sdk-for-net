# Implementation Plan: Publishing packages to nuget.org

**Branch**: `eng-002-nuget-org` | **Date**: 2026-11-29 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `eng/specs/002-nuget-org/spec.md` (#160)

## Summary

`release.yml` gets a destination (preview feed only, or the preview feed and nuget.org), a
`performance` job running the package's performance gate when it has one, and a `publish` job that runs
in the protected `nuget` environment after the GitHub release: it waits for the developer's approval,
signs in to nuget.org through Trusted Publishing (`NuGet/login`, no stored key) and pushes the very
`.nupkg` and `.snupkg` the run built. With nuget.org chosen, the pack job also refuses a first
nuget.org release without a prerelease label and a dependency missing from nuget.org.
Forestry.Raindrop becomes a shipping library, packed in CI and offered for release
([research](research.md) R10-R20).

## Technical Context

**Language/Version**: GitHub Actions workflows (YAML, bash steps); MSBuild props; .NET 10 SDK from
`global.json`

**Primary Dependencies**: `NuGet/login` v1.2.0 (pinned commit `8d196754…`, R11), the existing
`actions/checkout`, `actions/upload-artifact`, `actions/download-artifact` and local actions
(`eng/actions/setup`, `eng/actions/baseline`); nuget.org's public package index (R13, R14)

**Storage**: run artifacts (the packages and release notes, as today); GitHub releases (the preview
feed); nuget.org

**Testing**: a pull request touching `release.yml` runs its dry run (spec 001); a dry run started by
hand on `main` after merging; the first real run is #161's `1.0.0-rc.1`

**Target Platform**: GitHub-hosted `ubuntu-latest` runners

**Project Type**: CI/CD (the eng silo)

**Performance Goals**: none beyond spec 001's: the performance gate gates allocations and memory,
never timings (R15)

**Constraints**: no stored secret (S0); one publishing workflow (C0); the policy on nuget.org names
`release.yml` and the `nuget` environment, so neither may be renamed without editing the policy

**Scale/Scope**: one workflow changed (`release.yml`), one matrix entry (`ci.yml`), one props file
(Raindrop), `doc/dev/Pipelines.md` and the root README

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.* Constitution 1.1.0.

| Rule | How this plan meets it | Pre | Post |
|---|---|---|---|
| C0 Published only by the pipeline | `publish` runs only from `main` through `release.yml`; the policy accepts nothing else | Pass | Pass |
| C1 Independent versions | per package, as today; Raindrop's `.csproj` version matches its changelog (R18) | Pass | Pass |
| C2 Packaging gate | `performance` job in the release run (R15); the build gate unchanged | Pass | Pass |
| C3 Same build locally and in CI | each new step has its local command in the contract | Pass | Pass |
| C4 Reproducible packages | the pushed files are the run's artifacts, never rebuilt (R11) | Pass | Pass |
| C5 Design ownership | R10-R20 are proposals until the developer confirms them; the environment is the developer's to create (R20) | Pass | Pass |
| C6 Tried before merged | the pull request dry run shows `publish` skipped (R19); a hand-started dry run before #161 | Pass | Pass |
| C7 Approved before public | `environment: nuget` with the developer as reviewer; first nuget.org release a prerelease (R11, R13) | Pass | Pass |
| D0 Engineering is documented | `doc/dev/Pipelines.md` and the root README in the same change (R20) | Pass | Pass |
| S0 No secrets | Trusted Publishing; `contents: read, id-token: write` on `publish`; the user name a variable (R11, R12) | Pass | Pass |
| S1 Supply chain | `NuGet/login` pinned to a commit; Dependabot already updates actions | Pass | Pass |
| A0 Silo owns `.github/` and `eng/` | every change is in this silo's files, plus Raindrop's `Directory.Build.props` (a package opting in) | Pass | Pass |

No violations.

## Project Structure

### Documentation (this feature)

```text
eng/specs/002-nuget-org/
├── plan.md              # This file
├── research.md          # R10-R20
├── data-model.md        # The run's inputs, jobs and states
├── quickstart.md        # Validation scenarios
├── contracts/
│   └── release-workflow.md   # release.yml after spec 002
├── checklists/
│   └── requirements.md
└── tasks.md             # /speckit-tasks
```

### Source

```text
.github/workflows/
├── release.yml          # destination input; resolve outputs; performance and publish jobs; nuget.org checks in pack
└── ci.yml               # Forestry.Raindrop in the pack matrix
sdk/raindrop/Forestry.Raindrop/
├── Directory.Build.props   # IsShippingLibrary
└── src/Forestry.Raindrop.csproj   # Version 1.0.0-beta.3, matching CHANGELOG.md
doc/dev/Pipelines.md     # releasing to nuget.org; repository settings
README.md                # where packages are published
```

**Structure Decision**: no new workflow: `release.yml` stays the one publishing workflow (C0) and the
one the nuget.org policy names.

## Complexity Tracking

None.
