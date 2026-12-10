# Quickstart: validating spec 003

Run from the repository root. Real-shaped tests read the committed masked samples, or `STANFORD_HPR_FOLDER` when set
(A4).

## Prerequisites

- The .NET SDK named in `global.json`.
- For SC-001, SC-002 and SC-006 over all documents: the local masked samples (246 Harvesting documents) in the folder
  `STANFORD_HPR_FOLDER` names; the committed samples cover one document per contract.

## Build and test

```powershell
dotnet test sdk/stanford/Forestry.StanForD/Forestry.StanForD.slnx
```

```powershell
dotnet test sdk/stanford/Forestry.StanForD.Harvesting/Forestry.StanForD.Harvesting.slnx
```

```powershell
dotnet test sdk/azure/Forestry.ADX.StanForD/Forestry.ADX.StanForD.slnx
```

```powershell
dotnet test samples/stanford/Forestry.Samples.StanForD.slnx
```

```powershell
dotnet pack sdk/stanford/Forestry.StanForD.Harvesting/src/Forestry.StanForD.Harvesting.csproj -o artifacts/local
```

## Scenarios

| # | Scenario | Expected | Spec |
|---|---|---|---|
| 1 | Deserialize every masked sample with `AddHarvesting` | same number of stems and logs as before the move; members equal apart from `Id`, `MachineKey`, `MachineOwnerID` | US1, SC-006 |
| 2 | List Forestry.StanForD's public types | machine, definitions, parts, `Metric`, `Identification`, `StanForDOptions`, `PolicyReaction`, `StanForDContext`; no stem, log, header or `AddHarvesting` | US1 scenario 2 |
| 3 | A stem's and a log's `Id` | `{MachineKey}_{StemKey}`, `{MachineKey}_{StemKey}_{LogKey}` | US2, FR-002 |
| 4 | Distinct stem `Id`s over all local samples | 35,605, equal to distinct `MachineKey` + `StemKey` pairs; every copy of a stem has its copies' `Id` | SC-001, SC-002 |
| 5 | Two machines, equal stem keys | different `Id`s | US2 scenario 3, C1 |
| 6 | Machine key "123456789012345678" with each `PolicyReaction` | `Fail` throws naming the machine; `Warn` writes `MachineKeyNotGuid` once; `Ignore` nothing; the key is used as written in every case | FR-018, FR-019 |
| 7 | Machine key missing or empty | fails, naming the stem and the key, whatever the setting | FR-006 |
| 8 | Object without a contract number with each `PolicyReaction` | `Fail` throws naming the object; `Warn` writes `ContractNumberMissing` once per object; `Ignore` nothing; stems' contract empty | FR-022 |
| 9 | The same stem uploaded through Forestry.ADX.StanForD without a contract | fails, naming the stem and why | FR-022 |
| 10 | A contract "A/B" or "03-687" uploaded | fails, naming the stem and saying the contract must be digits; nothing encoded | FR-023 |
| 11 | `UniqueStems()` and `UniqueLogs()` for contract 03687424 | 6,024 stems, 16,659 logs (`KustoTests`; the real cluster when available) | US4, SC-004 |
| 12 | Each interpretation built from members alone | a test per interpretation passes | US3, SC-003 |
| 13 | Forestry.ADX.StanForD's performance test, before and after | per-stem time within the test's margin | SC-005 |

## Listening to warnings

See [contracts/diagnostics.md](contracts/diagnostics.md):

```powershell
dotnet-trace collect --providers Forestry-StanForD -- dotnet run --project samples/stanford/harvesting/src
```

## Documentation check

- Forestry.StanForD's README "Identification": StanForD's intent, sources (schema, the 2010 introduction, Skogforsk's
  answer and Virkesvärdestest 2025), limits, the control-system finding (FR-007, FR-017).
- All READMEs highlight where StanForD's documentation falls short (FR-024); Forestry.ADX.StanForD's says why it
  holds the contract to digits.
- Forestry.StanForD.Harvesting's README: what it holds, how it constructs `Id`, why the defaults are `Ignore` and
  `Warn`, the goals no longer contradicting the samples or the schema (FR-018, FR-020 to FR-022).
- Doc comments of `Identification`, `Metric`, `Stem`, `Log`, `Machine` and the definitions match (FR-008, FR-017).
- Constitution 2.0.0 (R33).
