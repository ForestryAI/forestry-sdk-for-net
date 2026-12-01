# Quickstart: validating spec 001

How to check that Forestry.Core is a thin package on System.ClientModel. See
[contracts/public-api.md](contracts/public-api.md) for the surface and the behaviours tested.

## Prerequisites

- .NET 10 SDK; the repository on branch `core-001-pipeline`.
- No network needed by the tests; restoring packages needs the SDK's feeds.

## 1. Build and test

```powershell
dotnet test sdk/core/Forestry.Core/Forestry.Core.slnx
```

Expected: all tests pass in under 10 seconds (SC-005), including `SystemClientModelGapTests`. If that
test fails, System.ClientModel has fixed #64378: remove the retry workaround (C2).

## 2. The public surface

```powershell
dotnet build sdk/core/Forestry.Core/src/Forestry.Core.csproj -warnaserror
```

Expected: no missing-docs warning (FR-012). The test asserting no old type remains passes; the package
exposes only `ForestryClientPipeline`, `ForestryRetryPolicy` and `ActionPipelinePolicy` (SC-001).

## 3. Size

```powershell
git diff --stat main -- sdk/core/Forestry.Core/src
```

Expected: the source shrinks from about 2,000 lines to a few hundred (SC-001).

## 4. README

Read `sdk/core/Forestry.Core/README.md` against R11: why System.ClientModel, a quick start, what
Forestry adds with Java and Python counterparts, pipeline policies per position and per call, the gaps.
`ReadmeTests` runs each code block (FR-008, SC-005). The SDK README and the StanForD Harvesting,
Parquet and Biometria READMEs say "pipeline policy", not "directive" (R10).

## 5. Release dry run

Run the release workflow on GitHub with package `Forestry.Core`, destination preview, dry run on.
Expected: packed without errors (SC-006). Amended 2026-12-01: nuget.org is allowed too (FR-014); its
publish step waits for the developer's approval in the `nuget` environment.
