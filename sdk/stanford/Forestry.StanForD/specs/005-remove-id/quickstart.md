# Quickstart: validating spec 005

Run from the repository root. Needs the .NET SDK in `global.json`.

## Build and test

```powershell
dotnet test sdk/stanford/Forestry.StanForD/Forestry.StanForD.slnx
```

```powershell
dotnet test sdk/stanford/Forestry.StanForD.Harvesting/Forestry.StanForD.Harvesting.slnx
```

```powershell
dotnet test sdk/stanford/Forestry.StanForD.Forwarding/Forestry.StanForD.Forwarding.slnx
```

```powershell
dotnet test sdk/azure/Forestry.ADX.StanForD/Forestry.ADX.StanForD.slnx
```

```powershell
dotnet test samples/stanford/Forestry.Samples.StanForD.slnx
```

## The baseline

Needs the whole masked contracts (`.gz`), which are only local. From this folder:

```powershell
dotnet run -c Release baseline.cs -- ../../../../../samples/stanford/documents
```

The counts and hashes must equal those in [research.md](research.md), R56.

## Scenarios

| # | Scenario | Expected | Spec |
|---|---|---|---|
| 1 | Look for `Id` on every metric type | None | FR-001 |
| 2 | The baseline, before and after | The same counts and hashes | SC-001, SC-002 |
| 3 | Build every interpretation's identity from the members, over the committed samples | As many as distinct metrics; no member it needs is missing | FR-004, US1-1, US1-2 |
| 4 | Two machines with equal keys | Told apart by each interpretation's members | US1-3 |
| 5 | A document without a machine key, or with an empty one | Fails, naming what is missing | FR-006 |
| 6 | Upload with no choice | Forestry AI's manifests | FR-008 |
| 7 | Set a reading option, then choose an interpretation | The reading option is kept. Before the change it is lost | FR-010 |
| 8 | Run the forwarding sample | The same figures; the sentence about copies names the members | SC-003 |
| 9 | Compare the four tables' columns with the metrics | The same, without `Id` | FR-011 |
| 10 | Search code, scripts, samples and READMEs for a metric's `Id` | Only in change logs and earlier specs | SC-004 |
| 11 | The performance tests, and the baseline's time | No slower | SC-005 |
| 12 | Pack the four packages against their last releases | Only the removals in [public-api.md](contracts/public-api.md) are reported | R61 |
