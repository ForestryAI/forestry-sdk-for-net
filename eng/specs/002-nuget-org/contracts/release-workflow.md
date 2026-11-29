# Contract: `.github/workflows/release.yml` after spec 002

Replaces spec 001's contract (`eng/specs/001-ci-cd/contracts/release-workflow.md`) where they differ.

**Triggers**: unchanged: `workflow_dispatch` from `main`; `pull_request` on changes to `release.yml`,
`build-test.yml`, `eng/Directory.Build.Common.targets` or `eng/actions/**`, a dry run of `Forestry.Xml`.
**Inputs**: `package` (choice, now with `Forestry.Raindrop`), `dry-run` (boolean, default `true`),
`destination` (choice: `preview` default, `preview and nuget.org`).
**Permissions**: `contents: read` by default; `release`: `contents: write`; `publish`:
`contents: read`, `id-token: write`, environment `nuget` (S0). No secrets besides `GITHUB_TOKEN`.

## Steps

| # | Step | Local command | Refuses when |
|---|---|---|---|
| 1 | Refuse unless on `main`; refuse nuget.org for a package not in `NUGET_ORG_PACKAGES` (today `Forestry.Raindrop`, R10a); resolve the package's folder, test project, and whether it has `Performance.runsettings` | – | Ref is not `main`; nuget.org chosen for a package not listed |
| 2 | `checks`: `build-test.yml` for the package (unchanged) | `dotnet test <package .slnx>` | Any failure |
| 2a | `performance`: `performance.yml` when the package has performance tests (new, C2) | `dotnet test <test project> -s <test folder>/Performance.runsettings` | A gate fails |
| 3 | Version is new (unchanged; also rules out promotion, FR-007a) | `gh release view <PackageId>/v<Version>` | Release or tag already exists |
| 3a | **nuget.org chosen**: a first nuget.org release is a prerelease (new, C7) | `curl -sf https://api.nuget.org/v3-flatcontainer/<id>/index.json` | 404 and the version has no `-` label |
| 4 | Package validation against the last GitHub release (unchanged) | `dotnet pack … -p:PackageValidationBaselinePath=…` | Breaking API change not intended |
| 5 | Pack, release notes required (unchanged) | `dotnet pack <src .csproj> -c Release -p:ContinuousIntegrationBuild=true -p:Release=true` | No dated heading; packaging gate |
| 6 | Dependencies released (unchanged), and **nuget.org chosen**: on nuget.org too (new) | `gh release view …`; `curl -sf https://api.nuget.org/v3-flatcontainer/<dependency>/<version>/<dependency>.<version>.nupkg -I` | A dependency has no release, or is not on nuget.org |
| 7 | **Dry run stops here**: packages uploaded as run artifacts (unchanged) | – | – |
| 8 | `release`: tag and GitHub release (unchanged; needs `pack`, and `performance` succeeded or skipped) | `gh release create …` | – |
| 9 | `publish` (**nuget.org chosen**): waits for approval in `nuget`; downloads the artifacts; signs in with `NuGet/login`; pushes (new) | `dotnet nuget push <nupkg> --api-key <key> --source https://api.nuget.org/v3/index.json --skip-duplicate` | nuget.org refuses the push (its message shown) |

## Outputs

As spec 001, and with nuget.org chosen and approved: the version on nuget.org with its symbols, its
page showing the package's README. A version already on nuget.org is reported as skipped.
