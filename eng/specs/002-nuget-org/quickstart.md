# Quickstart: validating eng spec 002

**Plan**: [plan.md](plan.md) | Contract: [contracts/release-workflow.md](contracts/release-workflow.md)

## Prerequisites

The one-time settings in [data-model.md](data-model.md#one-time-settings-developer-r20) done by the
developer: the `nuget` environment, its reviewer and branch rule, and its `NUGET_USER` variable.

## Scenarios

| # | Scenario | How | Expected |
|---|---|---|---|
| 1 | The pull request that changes `release.yml` | its checks | The release dry run passes; `performance` runs for Forestry.Xml; `release` and `publish` are skipped (FR-007, SC-004) |
| 2 | CI on the same pull request | its checks | `pack (Forestry.Raindrop)` passes (US3) |
| 3 | A dry run of Forestry.Raindrop on `main`, destination nuget.org, its changelog heading dated | Actions → release, after #161's version is merged | Checks, `performance` and `pack` pass; the first-release check accepts `1.0.0-rc.1` (a prerelease); `release` and `publish` skipped. A manual run, dry or not, packs with `-p:Release=true`, so an undated heading is refused with FSDK00003 (as with `1.0.0-beta.3`, 2026-11-29) |
| 4 | A real run with destination `preview` | any later release | A GitHub release; `publish` skipped; no approval asked (US1-3) |
| 5 | The first real run to nuget.org | #161, `1.0.0-rc.1` | A GitHub release; the run waits in `nuget`; after approval the version is on nuget.org with its README; `dotnet add package Forestry.Raindrop --prerelease` works (SC-001, SC-003) |
| 6 | The same version published again | rerun `publish` | Reported as already on nuget.org; the run passes (FR-006) |
| 7 | A version without a prerelease label as a first nuget.org release | a dry run with a test version (not merged) | Refused by the first-release check (FR-008) |
| 8 | The secrets list | Settings → Secrets and variables → Actions | No nuget.org key (SC-002) |

## Documentation check

`doc/dev/Pipelines.md`'s "Releasing a package" alone lets the developer release to nuget.org; the root
README says where each package is published (US4).
