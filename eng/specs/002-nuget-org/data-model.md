# Data model: Publishing packages to nuget.org

See [research](research.md) for the reasons (R-numbers).

## Release run inputs

| Input | Values | Default | Meaning |
|---|---|---|---|
| `package` | the shipping libraries, now with `Forestry.Raindrop` | – | which package to release (R18) |
| `dry-run` | true / false | true | pack only, publish nothing anywhere |
| `destination` | `preview`, `preview and nuget.org` | `preview` | where a real run publishes (R10) |

## Jobs and when they run

| Job | Runs when | Permissions | Environment |
|---|---|---|---|
| `resolve` | always (refuses any ref but `main` on a manual run) | `contents: read` | – |
| `checks` | after `resolve` | `contents: read` | – |
| `performance` | after `resolve`, when the package's test folder has `Performance.runsettings` (R15) | `contents: read` | – |
| `pack` | after `resolve` | `contents: read` | – |
| `release` | manual, not a dry run, on `main`; after `pack`, and `performance` succeeded or was skipped | `contents: write` | – |
| `publish` | as `release`, and the destination includes nuget.org; after `release` (R11) | `contents: read`, `id-token: write` | `nuget` |

## Checks added to `pack` when nuget.org is chosen

| Check | Source | Refuses when |
|---|---|---|
| First nuget.org release is a prerelease (R13, C7) | nuget.org's package index for the package | no nuget.org version exists and the version has no `-` label |
| Dependencies on nuget.org (R14) | the `.nuspec`'s Forestry dependencies, nuget.org's index per dependency | a dependency version is not on nuget.org |

## States of a release with nuget.org chosen

**Checked and packed** → **GitHub release created** (the preview) → **waiting for approval** →
**approved**: pushed to nuget.org (or reported as already there) | **rejected** or timed out: nothing on
nuget.org, the GitHub release stays as the preview. A failed push can be rerun on its own; it pushes the
run's own artifacts.

## One-time settings (developer, R20)

| Setting | Where | Value |
|---|---|---|
| Environment | Settings → Environments | `nuget`; required reviewer: the developer; deployment branches: `main` |
| Variable | the `nuget` environment's variables | `NUGET_USER` = the developer's nuget.org user name |
| Trusted Publishing policy | nuget.org (done 2026-11-29) | owner `ForestryAI`, repository `forestry-sdk-for-net`, workflow `release.yml`, environment `nuget`, `Forestry.*` |
