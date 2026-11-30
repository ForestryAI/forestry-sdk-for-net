# Quickstart: validating StanForD spec 002

**Plan**: [plan.md](plan.md) | Contracts: [masking tool](contracts/masking-tool.md),
[Harvesting sample](contracts/harvesting-sample.md)

## Prerequisites

.NET 10 SDK. For masking and the deny-list test only: the developer's staging folder, with `mapping.json` at its
top.

## Build and test

```bash
dotnet test samples/stanford/Forestry.Samples.StanForD.slnx
dotnet test sdk/stanford/Forestry.StanForD/Forestry.StanForD.slnx
```

Expected: all pass; the StanForD real-document tests run (not skipped) over the committed samples.

## Scenarios

| # | Scenario | Where | Expected |
|---|---|---|---|
| 1 | Each masking kind over a fragment | masking tests | masked and of the same kind; kept values equal; `Extension` and the five definitions removed, the same stems and logs (US1-2, US1-7) |
| 2 | One value in two fragments; a rerun with the mapping | masking tests | the same mask; the same bytes (US1-3, US1-4) |
| 3 | A fragment with an element without a rule | masking tests | the document refused, naming the element (FR-014) |
| 4 | Stem coordinates of one object | masking tests | distances within 0.5 m; far away and turned (US1-6) |
| 5 | Masking the chosen contracts | the tool, locally | exit code 0; `documents/<masked>/…` with gzip and the smallest document per message as plain XML, only the plain XML committed (US1-1) |
| 6 | The deny-list test | masking tests, `STANFORD_STAGING_FOLDER` set | passes over every sample; a planted real value fails, naming file and kind (US1-5) |
| 7 | Masked against original | StanForD tests with `STANFORD_HPR_FOLDER` and without | the same counts of stems and logs, equal measurements (US2-3, SC-004) |
| 8 | Real-document tests in CI | the pull request | run over the samples, pass (US2-1, SC-003) |
| 9 | The Harvesting sample, cap 100 | its tests; `dotnet run -- --cap 100` | `stems.jsonl`, `logs.jsonl`, at most 100 lines, ending at a stem boundary (US3) |
| 10 | Size | `du -sh samples/stanford/documents` | a few megabytes (SC-006) |

## Validated (2026-11-30)

- Build and test: all pass; with only the committed samples (a clean clone) too.
- 1-4, 6: the masking tests, the deny-list test with `STANFORD_STAGING_FOLDER` set.
- 5: the developer masked 8 contracts, exit code 0, `--check` found no real value.
- 7: all StanForD tests against each of the 8 contracts' originals.
- 8: the pull request's CI.
- 9: `--cap 100` wrote 97 lines; the default cap 9,999 telemetries from 24 documents.
- 10: 19 plain XML documents, 4 MB.

## Documentation check

`samples/README.md` and `samples/stanford/README.md` say why the samples exist and how they were
masked; Forestry.StanForD's README and the SDK README point to them (FR-023).
