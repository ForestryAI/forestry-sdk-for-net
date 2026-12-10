# Implementation Plan: Each stem and log once

**Spec**: [spec.md](spec.md) | **Date**: 2026-12-04

## Change

Two lines of [`Harvesting.kql`](../../../Forestry.ADX.StanForD/kusto/Harvesting.kql): what each function groups by.

```kusto
// UniqueStems
| summarize arg_max(HarvestingCreationTime, *) by Contract, Id, StemNumber, DBH, SpeciesGroupKey
// UniqueLogs
| summarize arg_max(HarvestingCreationTime, *) by Contract, Id, StemNumber, MachineLength, MachineDiameterButtOverBark, MachineDiameterTopOverBark
```

No package code changes, and nothing is added to what is uploaded.

## Tests

In `Forestry.ADX.StanForD/test/KustoTests.cs`, without a cluster: the tests read the columns each function groups by from
the script, and group uploaded masked telemetries by them.

| Test | Checks |
|---|---|
| `Copy_ItShould_BeTheSame` | a later copy with another position or volume is the same stem or log |
| `ReusedKey_ItShould_BeAnother` | the same `Id` with another stem number, diameter, species group or length is another |
| `WipedComputer_ItShould_KeepNearlyAll` | SC-002: at least 99% of stems and logs with reused keys and stem numbers are kept |

SC-001 and SC-003 are checked by hand on a real cluster (spec 001, T062).

## Constitution check

C1 (the packages never call ADX), C5 (shells reviewed before code), A4 (masked samples) and D0 (README) hold; scope needs 1.2.0.
