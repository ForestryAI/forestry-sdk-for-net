# Feature Specification: Publishing packages to nuget.org

**Feature Branch**: `eng-002-nuget-org`

**Created**: 2026-11-29

**Status**: Implemented (2026-11-29; #167)

**Issue**: #160 is this spec's feature (it also records the engineering constitution 1.1.0); its
stories become sub-issues once tasks exist. The first package to use it is Forestry.Raindrop (#161).

**Input**: User description: "Eng spec 002 (#160): publish packages to nuget.org with Trusted
Publishing behind the developer's manual approval. A GitHub environment `nuget` (developer as
required reviewer, main only); a publish job in release.yml after the release job, running in that
environment with id-token: write only, signing in with NuGet/login (pinned, nuget.org user name from a
repository variable) and pushing the same .nupkg and .snupkg the release job built, --skip-duplicate;
a per-run choice preview feed only (default) or preview feed and nuget.org; the release run also runs
the performance gate (constitution 1.1.0 C2); package validation baseline from the last nuget.org
release; Forestry.Raindrop added to the pack and release matrices and marked a shipping library;
doc/dev/Pipelines.md and the root README say where packages are published; a dry run on a pull request
shows the publish job planned and skipped. Constitution 1.1.0 C7: first nuget.org release a
prerelease."

## Driving needs

- **The first public Forestry package** (developer, 2026-11-29): Forestry.Raindrop, an identity
  generator without external resources, available at no cost, announced on the developer's LinkedIn
  business page.
- **More mature CI/CD** (developer): eng spec 001 stopped at the preview feed (GitHub releases) and
  left nuget.org, behind a manual approval, for a later spec: this one.
- **Already set up on nuget.org** (developer, 2026-11-29): a Trusted Publishing policy for GitHub
  Actions: owner `ForestryAI`, repository `forestry-sdk-for-net`, workflow `release.yml`, environment
  `nuget`, packages `Forestry.*`, owned by the developer's nuget.org account. No API key exists.

## What exists today

From eng spec 001 (read 2026-11-29):

- `release.yml` is started by hand from `main` for one package, a dry run by default. It runs CI's
  build-and-test checks, reads the version, refuses a version already released, packs against the last
  release as a baseline (package validation), refuses a Forestry dependency without a release, and
  creates the tag `<Package>/v<version>` and a GitHub release with the `.nupkg` and `.snupkg`.
- **The release run does not run the performance gate**, which constitution C2 requires before
  publishing (found in #160's constitution check; C2's check now says so).
- **Forestry.Raindrop is checked but not packed or released**: it is not a shipping library and is in
  neither the pack nor the release list.

## Clarifications

### Session 2026-11-29

- Q: Can a version already on the preview feed be published to nuget.org later? → A: No: nuget.org takes
  a version only in the run that creates its GitHub release; to try first, release `rc.1` to the preview
  feed and `rc.2` to nuget.org.

## User Scenarios & Testing *(mandatory)*

Two people use this feature, as in spec 001: the **developer** releases a package when it is ready,
and approves its publication; a **user** of the SDK installs a released package from nuget.org with
nothing but `dotnet add package`.

### User Story 1 - A release reaches nuget.org after the developer's approval (Priority: P1)

The developer starts a release of a package and chooses where it goes: the preview feed only (the
default), or the preview feed and nuget.org. With nuget.org chosen, the run builds, tests and packs as
today, creates the GitHub release, and then waits for the developer's approval; once approved, it
publishes the very packages it built to nuget.org, without any key stored anywhere.

**Why this priority**: It is the feature: without it nothing Forestry makes is installable from
nuget.org.

**Independent Test**: A dry run on a pull request shows the publish step planned and skipped; a real
run of a prerelease with nuget.org chosen waits for approval, publishes after it, and the package is
installable from nuget.org.

**Acceptance Scenarios**:

1. **Given** a release run with nuget.org chosen, **When** the packages are built and the GitHub
   release created, **Then** the run waits for the developer's approval before anything reaches
   nuget.org.
2. **Given** the developer's approval, **When** publishing runs, **Then** the same package and symbols
   files attached to the GitHub release are published to nuget.org, signed in without any stored key.
3. **Given** a release run with the preview feed only (the default), **When** it completes, **Then**
   nothing is published to nuget.org and no approval is asked for.
4. **Given** a dry run, or a pull request touching the release workflow, **When** it runs, **Then** the
   publish step is shown and skipped, and nothing is published anywhere.
5. **Given** a publish run repeated for a version already on nuget.org, **When** it runs, **Then** the
   version is reported as already there and the run does not fail on it.
6. **Given** the developer rejects the approval, **When** the run ends, **Then** nothing is on
   nuget.org and the GitHub release stays as the preview.

---

### User Story 2 - The release run passes the whole packaging gate (Priority: P1)

A release run also runs the performance gate for a package that has performance tests, before
anything is published (constitution C2), and refuses to publish to nuget.org a package whose Forestry
dependencies are not on nuget.org.

**Why this priority**: A public release must meet the gate the constitution sets; a nuget.org package
whose dependency is only on the preview feed cannot be installed.

**Independent Test**: A dry run of a package with performance tests shows the performance gate run;
a package depending on a Forestry package that is not on nuget.org is refused for nuget.org.

**Acceptance Scenarios**:

1. **Given** a release of a package with performance tests, **When** the run checks it, **Then** the
   performance gate runs, and a failure stops the release before anything is published.
2. **Given** a release of a package without performance tests, **When** the run checks it, **Then**
   there is no performance step and nothing fails for its absence.
3. **Given** a release to nuget.org of a package depending on a Forestry package version not on
   nuget.org, **When** the run checks its dependencies, **Then** it is refused, naming the dependency.

---

### User Story 3 - Forestry.Raindrop can be released (Priority: P1)

Forestry.Raindrop is packed in CI and offered as a package to release, so #161 can publish its first
release candidate.

**Why this priority**: Raindrop is the first package for nuget.org (#161).

**Independent Test**: CI packs Raindrop on every pull request; a dry run of a Raindrop release packs
it with symbols and SourceLink and passes its performance gate.

**Acceptance Scenarios**:

1. **Given** a pull request, **When** CI runs, **Then** Raindrop is packed like the other shipping
   packages.
2. **Given** a release run, **When** the developer chooses the package, **Then** Raindrop is one of
   the choices.
3. **Given** a dry run of a Raindrop release, **When** it packs, **Then** the package has its README,
   symbols and SourceLink, and passes the packaging gate.

---

### User Story 4 - Where packages are published is documented (Priority: P2)

The developer documentation and the root README say where packages are published (the preview feed
and nuget.org), how a release reaches nuget.org (the choice, the approval, Trusted Publishing and why
no key is stored), and how to install a package.

**Why this priority**: Constitution D0; follows the workflow it describes.

**Independent Test**: Following `doc/dev/Pipelines.md` alone, the developer can release a package to
nuget.org; the root README tells a user where to install from.

**Acceptance Scenarios**:

1. **Given** `doc/dev/Pipelines.md`, **When** the developer reads "Releasing a package", **Then** it
   describes the nuget.org choice, the approval, the one-time repository settings and the local
   commands for each step.
2. **Given** the root README, **When** a user looks for how to install, **Then** it says which
   packages are on nuget.org and which only on the preview feed.

### Edge Cases

- **A version already on the preview feed** (developer, 2026-11-29): nuget.org takes a version only in
  the run that creates its GitHub release, never later: the existing check refusing a version already
  released also refuses it for nuget.org. To try a version first, release it to the preview feed
  (e.g. `1.0.0-rc.1`), then the next one (`1.0.0-rc.2`) with nuget.org chosen.
- **nuget.org rejects the push** (the policy does not match, the version is invalid): the run fails
  with nuget.org's message; the GitHub release already exists as the preview, and the publish job can
  be rerun after fixing the cause.
- **A first nuget.org release that is not a prerelease** (constitution C7): refused.
- **The approval is never given**: the run waits until GitHub's timeout and ends without publishing.
- **A pull request from a fork**: it can never reach the publish step or the environment (S0).
- **A rerun of only the publish job**: publishes the packages from the original run, not rebuilt ones.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: A release run MUST offer a choice of destination: the preview feed only (default) or the
  preview feed and nuget.org.
- **FR-001a**: Only the packages the release workflow lists as ready for nuget.org MAY be released there;
  today only Forestry.Raindrop. Any other package with nuget.org chosen MUST be refused at the start of
  the run, naming the list (developer, 2026-11-29).
- **FR-002**: With nuget.org chosen, publishing to nuget.org MUST wait for the developer's approval in
  the protected `nuget` environment, limited to `main` (constitution C7).
- **FR-003**: Publishing MUST sign in to nuget.org through Trusted Publishing; no API key or other
  secret is stored in the repository, its settings or the logs (S0). The nuget.org user name comes from
  a repository variable.
- **FR-004**: The publish step MUST have only the permission to request the sign-in token, and nothing
  writable (S0).
- **FR-005**: The packages published to nuget.org MUST be the same files the run built and attached to
  the GitHub release, never rebuilt (C4).
- **FR-006**: A version already on nuget.org MUST be reported and skipped, not fail the run.
- **FR-007**: A dry run, and a pull request touching the release workflow, MUST show the publish step
  and skip it (C6).
- **FR-007a**: nuget.org MUST take a version only in the run that creates its GitHub release; a version
  already released to the preview feed is not published to nuget.org later (no promotion).
- **FR-008**: A package's first nuget.org release MUST be a prerelease (C7); a first release without a
  prerelease suffix is refused for nuget.org.
- **FR-009**: The release run MUST run the performance gate for a package that has performance tests,
  before anything is published (C2).
- **FR-010**: A release to nuget.org MUST be refused when a Forestry dependency of the package is not on
  nuget.org, naming it.
- **FR-011**: Package validation MUST compare against the package's last release, as today (every
  nuget.org release is also a GitHub release, so the last GitHub release is the baseline).
- **FR-012**: Forestry.Raindrop MUST be a shipping library, packed in CI and offered by the release
  workflow.
- **FR-013**: Every third-party action added MUST be pinned to a commit (S1).
- **FR-014**: `doc/dev/Pipelines.md` MUST describe the nuget.org path, the approval, the one-time
  settings (the environment, its reviewer, the repository variable, the nuget.org policy) and each
  step's local command; the root README MUST say where packages are published and how to install
  them (D0).

### Key Entities

- **Destination**: where a release goes: the preview feed (GitHub releases), or the preview feed and
  nuget.org.
- **The `nuget` environment**: GitHub's protected environment the publish step runs in; its required
  reviewer is the developer; limited to `main`.
- **Trusted Publishing policy**: nuget.org's record of which repository, workflow and environment may
  publish `Forestry.*` packages.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A Raindrop release candidate is installable from nuget.org with one command, and its
  nuget.org page shows its README, within one release run plus the developer's approval.
- **SC-002**: No secret is stored for publishing: the repository's secrets list has no nuget.org key.
- **SC-003**: Every release run with nuget.org chosen waits for approval; zero packages reach nuget.org
  without it.
- **SC-004**: A dry run and a pull request run publish nothing, and show the publish step as skipped.
- **SC-005**: A release of a package with performance tests runs its performance gate; a failing gate
  publishes nothing.

## Assumptions

- **One-time settings by the developer**: creating the `nuget` environment with themselves as
  required reviewer and limited to `main`, and the repository variable with their nuget.org user name;
  the nuget.org policy exists already.
- **The preview feed stays**: every release still creates a GitHub release, also when it goes to
  nuget.org, so the preview feed keeps every version and remains the baseline for package validation.
- **Unlisting** a broken nuget.org version is done by hand on nuget.org; the pipeline does not unlist.
- **The package owner** stays the developer's nuget.org account; a nuget.org organization and the
  `Forestry.` ID prefix reservation are later choices.
- **Not here**: releasing Raindrop itself (#161); releasing the other packages to nuget.org (each
  when it is ready); a nuget.org test instance.
