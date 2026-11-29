---

description: "Tasks for engineering spec 002: publishing packages to nuget.org"
---

# Tasks: Publishing packages to nuget.org

**Input**: Design documents from `eng/specs/002-nuget-org/` (spec.md, research.md R10-R20, plan.md,
data-model.md, contracts/release-workflow.md, quickstart.md) and `eng/.specify/memory/constitution.md`
1.1.0.

**Issue**: #160. Small enough for one issue: the stories are its checklist, not sub-issues. The first
use is #161 (Forestry.Raindrop `1.0.0-rc.1`).

**Tests**: The pipeline is tested by the acceptance runs in [quickstart.md](quickstart.md), run on this
spec's own pull request (C6), then by hand on `main` (a dry run before #161's first real run). No
package code is written, so no test shells.

**Gates in every story** (as spec 001):

- **Review gate**: the developer reviews the story's diff before it is pushed.
- **Local gate**: the story's local commands (contract) run as the workflow runs them; for Raindrop
  `dotnet test` and the performance gate pass.
- **Pull request gate**: this spec's pull request runs green with quickstart 1 and 2 (C6), the docs in
  the same pull request (D0).

**Branch**: `eng-002-nuget-org`, one pull request for the whole spec (it also carries constitution
1.1.0 and Raindrop's CI timing fix, #159).

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: The user story the task belongs to (US1-US4)
- Paths are relative to the repository root

## Not in this spec

Releasing Raindrop (#161) or any other package to nuget.org; unlisting; a nuget.org organization or ID
prefix reservation; a nuget.org test instance.

---

## Phase 1: Setup

- [x] T001 Developer confirms R10-R20 (C5); any change goes into research.md and the contract first (developer, 2026-11-29: confirmed with no changes)
- [ ] T002 Developer's one-time settings (R20, data model), any time before #161's real run: Settings → Environments → `nuget` with the developer as required reviewer and deployment branches limited to `main`; in it, the variable `NUGET_USER` = the developer's nuget.org user name. Not needed for the dry runs of this spec

---

## Phase 2: User Story 1 - A release reaches nuget.org after the developer's approval (Priority: P1) 🎯 MVP

**Goal**: `release.yml` publishes to nuget.org after approval, through Trusted Publishing (R10-R13, R16).

**Independent Test**: the pull request's dry run shows `publish` skipped; a hand-started dry run with
nuget.org chosen passes the first-release check (quickstart 1, 3).

### Implementation for User Story 1

- [x] T003 [US1] `destination` input in `.github/workflows/release.yml` (R10): `type: choice`, options `preview` and `preview and nuget.org`, default `preview`; the header comment names the contract `eng/specs/002-nuget-org/contracts/release-workflow.md` (2026-11-29: done; the header names both contracts and that the nuget.org policy names this file and the environment)
- [x] T004 [US1] First nuget.org release a prerelease in the `pack` job of `.github/workflows/release.yml` (R13, C7, FR-008): a step, `if` the trigger is `workflow_dispatch` and the destination includes nuget.org, asking `https://api.nuget.org/v3-flatcontainer/<id lower case>/index.json`; on 404 and a version without `-`, `::error::` naming the package and C7, exit 1 (2026-11-29: also fails on any other answer than 200 or 404 from nuget.org, rather than guessing)
- [x] T005 [US1] `publish` job in `.github/workflows/release.yml` (R11, R12): `needs: [resolve, pack, release]`; `if: github.event_name == 'workflow_dispatch' && inputs.dry-run == false && inputs.destination == 'preview and nuget.org' && github.ref == 'refs/heads/main'`; `environment: nuget`; `permissions: contents: read, id-token: write`; steps: checkout, `./eng/actions/setup`, `actions/download-artifact` (pinned as in `release`) of `release-<package>`, `NuGet/login@8d196754b4036150537f80ac539e15c2f1028841 # v1.2.0` with `user: ${{ vars.NUGET_USER }}`, then `dotnet nuget push release/packages/Release/<package>/<package>.<version>.nupkg --api-key ${{ steps.login.outputs.NUGET_API_KEY }} --source https://api.nuget.org/v3/index.json --skip-duplicate`, the `.snupkg` beside it pushed with it (2026-11-29: done; it publishes the summary line with the nuget.org link)
- [x] T006 [US1] `release`'s summary in `.github/workflows/release.yml`: when the destination includes nuget.org, the run summary says the push waits for approval in `nuget` (2026-11-29: a `Summary` step at the end of `release`)
- [x] T006a [US1] Packages allowed on nuget.org in `resolve` of `.github/workflows/release.yml` (R10a, FR-001a): `NUGET_ORG_PACKAGES: Forestry.Raindrop`; with nuget.org chosen, any other package refused, naming the list (developer, 2026-11-29, at US1's review)
- [x] T007 [US1] **Review gate**: the developer reviews the diff of T003-T006a (depends on T003-T006a) (developer, 2026-11-29: passed, with T006a added at the review)

**Checkpoint**: a real run can publish to nuget.org once T002 is done.

---

## Phase 3: User Story 2 - The release run passes the whole packaging gate (Priority: P1)

**Goal**: the performance gate in the release run; dependencies on nuget.org (R14, R15).

**Independent Test**: the pull request's dry run of Forestry.Xml runs `performance` (quickstart 1).

### Implementation for User Story 2

- [x] T008 [US2] `resolve` outputs in `.github/workflows/release.yml` (R15): `test-project`, `test-folder` and `performance` (`true` when `<test-folder>/Performance.runsettings` exists), per package in the existing folder case (2026-11-29: `resolve` checks out the repository to look for `Performance.runsettings`; the test project follows the convention `<folder>/test/<package>.Tests.csproj`, true for every package)
- [x] T009 [US2] `performance` job in `.github/workflows/release.yml` (R15, C2): `needs: resolve`, `if: needs.resolve.outputs.performance == 'true'`, `uses: ./.github/workflows/performance.yml` with the package, test project and test folder; `release` gets `needs: [resolve, pack, performance]` and an `if` adding `!cancelled() && needs.pack.result == 'success' && (needs.performance.result == 'success' || needs.performance.result == 'skipped')` (2026-11-29: `publish` also gets `!cancelled() && needs.release.result == 'success'`, since a skipped `performance` would otherwise skip it too; `performance.yml` joins the pull request paths that run the dry run)
- [x] T010 [US2] Dependencies on nuget.org in the `pack` job's dependency step of `.github/workflows/release.yml` (R14, FR-010): when the destination includes nuget.org, also `curl -sfI https://api.nuget.org/v3-flatcontainer/<dependency>/<version>/<dependency>.<version>.nupkg` per Forestry dependency, `::error::` naming the one missing (2026-11-29: the URL shape checked against a package on nuget.org (200) and `forestry.raindrop` (404))
- [x] T011 [US2] **Review gate**: the developer reviews the diff of T008-T010 (depends on T008-T010) (developer, 2026-11-29: passed with no changes)

---

## Phase 4: User Story 3 - Forestry.Raindrop can be released (Priority: P1)

**Goal**: Raindrop packed in CI and offered for release (R18).

**Independent Test**: `pack (Forestry.Raindrop)` passes on the pull request (quickstart 2).

### Implementation for User Story 3

- [x] T012 [P] [US3] `<IsShippingLibrary>true</IsShippingLibrary>` in `sdk/raindrop/Forestry.Raindrop/Directory.Build.props`, as `sdk/xml/Forestry.Xml/Directory.Build.props` (2026-11-29: done)
- [x] T013 [P] [US3] `<Version>1.0.0-beta.3</Version>` in `sdk/raindrop/Forestry.Raindrop/src/Forestry.Raindrop.csproj`, matching the top heading of its `CHANGELOG.md` (2026-11-29: done)
- [x] T014 [P] [US3] `Forestry.Raindrop` in the `pack` matrix of `.github/workflows/ci.yml`; the "checked but not released" comment left on Forestry.Core alone (2026-11-29: done)
- [x] T015 [US3] `Forestry.Raindrop` in the `package` choices and the folder case of `.github/workflows/release.yml` (with its test project and test folder, T008) (2026-11-29: done)
- [x] T016 [US3] Local gate: `dotnet pack sdk/raindrop/Forestry.Raindrop/src/Forestry.Raindrop.csproj -c Release -p:ContinuousIntegrationBuild=true` gives a `.nupkg` with `README.md`, and a `.snupkg`; `dotnet test` and the performance gate pass (2026-11-29: the `.nupkg` holds `README.md`, the XML docs, MIT, the description and tags, the repository and commit; a `.snupkg` beside it; CI's pack with `-p:VersionSuffixCi=1` gives `1.0.0-beta.3.ci.1`; `-p:Release=true` refuses with FSDK00003 until #161 dates the heading, as intended; 81 tests pass; the performance gate failed in Debug, since Raindrop's timing test held a Debug run to the Release baseline: fixed in Raindrop (#159) to assert timings only in Release builds, both configurations now pass)
- [x] T017 [US3] **Review gate**: the developer reviews the diff of T012-T016 (depends on T012-T016) (developer, 2026-11-29: passed, with the Raindrop timing fix)

---

## Phase 5: User Story 4 - Where packages are published is documented (Priority: P2)

**Goal**: D0, FR-014 (R20).

### Implementation for User Story 4

- [x] T018 [P] [US4] `doc/dev/Pipelines.md`: "Releasing a package" gains the destination, the approval in `nuget`, the first-release and dependency checks, what happens when the approval is rejected, and the local command per step; "Repository settings" gains the `nuget` environment (reviewer, branch rule, `NUGET_USER`) and the nuget.org policy's fields; the table of steps matches the contract (2026-11-29: also the two feeds and `NUGET_ORG_PACKAGES`, a table of the release's steps and local commands, and why no key is stored; the pull request row names `performance.yml` and `eng/actions/`)
- [x] T019 [P] [US4] Root `README.md`: where packages are published (nuget.org from #161 on, the preview feed for every release) and how to install from each (2026-11-29: an "Installing" section under Packages; Raindrop's status "first release on nuget.org next (#161)"; Forestry.Xml's status corrected to 1.0.0-beta.2)
- [x] T020 [US4] **Review gate**: the developer reviews the diff of T018-T019 (depends on T018-T019) (developer, 2026-11-29: passed with no changes)

---

## Phase 6: Polish & Cross-Cutting Concerns

- [x] T021 Pull request to `main` (the developer merges): quickstart 1 (the release dry run: `performance` run, `release` and `publish` skipped) and 2 (`pack (Forestry.Raindrop)`) green on it; #160's checklist ticked (2026-11-29: #167, merged by the developer; the release dry run of Forestry.Xml ran `resolve`, `checks`, `performance` and `pack`, with `release` and `publish` skipped; `pack (Forestry.Raindrop)` and every other job passed)
- [x] T022 After merging: quickstart 3, a dry run of Forestry.Raindrop on `main` with destination `preview and nuget.org`: checks, `performance` and `pack` pass, the first-release check accepts `1.0.0-beta.3`; spec status Implemented, then #161 can start (2026-11-29: run by the developer: `resolve`, `checks`, `performance`, and in `pack` the version, first-release (accepted `1.0.0-beta.3`) and baseline steps passed; `Pack` refused with FSDK00003, correctly: a run started by hand always packs with `-p:Release=true`, dry run or not, so a dry run needs a dated changelog heading; quickstart 3's expected result was wrong and is corrected; the dry run is repeated in #161 with `1.0.0-rc.1` dated)

---

## Dependencies & Execution Order

- **Setup**: T001 before any change; T002 by the developer, needed only for #161's real run.
- **US1**, **US2**, **US3**: all change `release.yml` except T012-T014, so they go one after another in
  the order written; US3's T012-T014 can be done at any time.
- **US4**: after US1-US3 (it describes them).
- **Polish**: after US4.

## Parallel Opportunities

- T012, T013, T014 (three files).
- T018, T019 (two files).

## Implementation Strategy

US1 alone makes nuget.org reachable; US2 makes the release meet C2 before #161; US3 makes Raindrop the
package to release; US4 documents it. One pull request, then #161.

## Notes

- `tasks.md` is the truth (G0); #160's checklist mirrors it.
- `release.yml` and the `nuget` environment are named in the nuget.org policy: renaming either means
  editing the policy.
