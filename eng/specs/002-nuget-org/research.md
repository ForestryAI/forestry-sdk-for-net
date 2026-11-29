# Research: Publishing packages to nuget.org

Decisions for eng spec 002 (#160), numbered on from spec 001's R1-R9. Each: decision, rationale,
alternatives. Facts checked on 2026-11-29 are marked **Checked**.

## R10 - The destination choice

- **Decision**: `release.yml` gets a `destination` input (choice): `preview` (default) or
  `preview and nuget.org`. `dry-run` stays as it is: a dry run publishes nothing anywhere, whatever the
  destination.
- **Rationale**: FR-001; the default keeps every existing release unchanged; two separate inputs keep
  "is this real" apart from "where does it go".
- **Alternatives considered**: a boolean `nuget-org` (reads less clearly in the run form); a separate
  publish workflow (the nuget.org policy names `release.yml`, and C0 has one publishing workflow).

## R10a - Which packages may go to nuget.org

- **Decision** (developer, at US1's review: "we are only publishing Forestry.Raindrop"): `release.yml`'s
  `resolve` step holds the list `NUGET_ORG_PACKAGES`, today only `Forestry.Raindrop`; with nuget.org
  chosen, any other package is refused at the start of the run, naming the list. A package joins the
  list in its own reviewed pull request when it is ready to be public.
- **Rationale**: which packages are public is a decision the developer makes per package, visible in
  the one publishing workflow; the nuget.org policy's `Forestry.*` alone would let any package through.
- **Alternatives considered**: narrowing the nuget.org policy's glob to `Forestry.Raindrop` (also
  works, but lives outside the repository, unreviewed; it can be narrowed as well); a property in each
  package's project (spread over many files, easy to miss in review).

## R11 - The publish job

- **Decision**: A job `publish` after `release`, run only when the destination includes nuget.org, the
  run is not a dry run, the trigger is `workflow_dispatch` and the ref is `main`:
  - `environment: nuget` (the approval, FR-002, C7);
  - `permissions: contents: read, id-token: write` (checkout and the sign-in token; nothing writable,
    FR-004);
  - downloads the run's artifact holding the `.nupkg` and `.snupkg` the pack job built (FR-005);
  - signs in with `NuGet/login`, pinned to v1.2.0's commit, `user: ${{ vars.NUGET_USER }}`, giving a
    short-lived API key as a step output (FR-003, FR-013);
  - `dotnet nuget push <nupkg> --api-key <step output> --source https://api.nuget.org/v3/index.json
    --skip-duplicate` (the `.snupkg` next to it is pushed with it; FR-006).
- **Checked**: `NuGet/login` (GitHub OIDC to a short-lived nuget.org key): latest release v1.2.0
  (2026-04-24), commit `8d196754b4036150537f80ac539e15c2f1028841`; inputs `user` (required),
  `token-service-url`, `audience`; output `NUGET_API_KEY`.
- **Rationale**: Trusted Publishing as the nuget.org policy expects (owner, repository, `release.yml`,
  environment `nuget`); the key lives only for the step.
- **Alternatives considered**: a stored API key (S0 forbids it where keyless exists); pushing from the
  release job (it has `contents: write`, and the approval would then gate the GitHub release too).

## R12 - The nuget.org user name

- **Decision**: An environment variable `NUGET_USER` on the `nuget` environment (not a secret: the
  user name is public on nuget.org), read as `vars.NUGET_USER` by the publish job.
- **Rationale**: FR-003; scoped to the one job that uses it.
- **Alternatives considered**: a repository variable (visible to every workflow); in the workflow file
  (ties the workflow to one person's account).

## R13 - A first nuget.org release is a prerelease

- **Decision**: With nuget.org chosen, the pack job asks nuget.org's public package index
  (`https://api.nuget.org/v3-flatcontainer/<id lower case>/index.json`): a 404 means the package has no
  nuget.org version yet, and then a version without a prerelease label is refused (FR-008, C7).
- **Checked**: the index answers 404 for `forestry.raindrop` and `forestry.xml` today.
- **Rationale**: nuget.org is the truth for what it holds; no credentials needed.
- **Alternatives considered**: inferring from GitHub releases (a preview release is not a nuget.org
  one).

## R14 - Dependencies on nuget.org

- **Decision**: With nuget.org chosen, the existing dependency check also asks nuget.org's index for
  each Forestry dependency's version, refusing the release when it is missing, naming it (FR-010).
- **Rationale**: a nuget.org package whose dependency is only on the preview feed cannot be restored.
- **Alternatives considered**: checking at push time (too late: the GitHub release would exist).

## R15 - The performance gate in the release run

- **Decision**: `resolve` also outputs the package's test project and whether its test folder has a
  `Performance.runsettings`; a job `performance` calls the existing `performance.yml` when it does
  (FR-009, C2). `release` (and so `publish`) needs it, running when it succeeded or was skipped.
- **Rationale**: the same phase as CI (spec 001 P10), so allocation and memory gates, never timings
  (spec 001 R6.7).
- **Alternatives considered**: running the performance tests inside `checks` (the phase would differ
  from CI's).

## R16 - No promotion

- **Decision**: unchanged: the existing "refuse a version already released" step refuses a version with
  a GitHub release, so nuget.org takes a version only in the run that creates its GitHub release
  (clarification, FR-007a).

## R17 - Package validation baseline

- **Decision**: unchanged: the last GitHub release (spec 001 P5), since every nuget.org release is also
  a GitHub release (FR-011).

## R18 - Forestry.Raindrop as a shipping library

- **Decision**: `<IsShippingLibrary>true</IsShippingLibrary>` in
  `sdk/raindrop/Forestry.Raindrop/Directory.Build.props`; an entry in `ci.yml`'s pack matrix; a choice
  and a folder case in `release.yml`; its `.csproj` version matching the top `CHANGELOG.md` heading
  (`1.0.0-beta.3`, unreleased; #161 renames it `1.0.0-rc.1` and dates it). Its comment in `ci.yml` (checked
  but not released) moves to Forestry.Core alone.
- **Rationale**: FR-012; the pack job packs every shipping library on every pull request (spec 001).
- **Alternatives considered**: releasing Raindrop without CI packing (a pack failure would surface only
  at release).

## R19 - The pull request dry run

- **Decision**: unchanged trigger (a pull request touching `release.yml` and friends runs a dry run of
  Forestry.Xml); the `publish` job's condition is false there, so the run shows it skipped (FR-007).
  `.github/workflows/release.yml`'s path list already covers the change.

## R20 - One-time settings and documentation

- **Decision**: the developer creates the `nuget` environment (required reviewer: the developer;
  deployment branches: `main` only; variable `NUGET_USER`). `doc/dev/Pipelines.md`: "Releasing a
  package" gains the destination, the approval and the nuget.org checks; "Repository settings" gains the
  environment and the nuget.org policy's fields. The root README gets an "Install" note: which packages
  are on nuget.org, which on the preview feed (FR-014, D0).
- **Rationale**: environment protection is a repository setting the developer owns (C5).
