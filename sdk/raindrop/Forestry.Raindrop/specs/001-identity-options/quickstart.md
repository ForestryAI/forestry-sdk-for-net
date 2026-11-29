# Quickstart: validating spec 001

**Plan**: [plan.md](plan.md) | API: [contracts/public-api.md](contracts/public-api.md)

## Prerequisites

.NET 10 SDK; the repository at `sdk/raindrop/Forestry.Raindrop/`.

## Build and test

```bash
dotnet test sdk/raindrop/Forestry.Raindrop/Forestry.Raindrop.slnx
dotnet test sdk/raindrop/Forestry.Raindrop/test/Forestry.Raindrop.Tests.csproj -s sdk/raindrop/Forestry.Raindrop/test/Performance.runsettings
```

Expected: all pass; performance no worse than the baseline in research R15.

## Scenarios

| # | Scenario | Where | Expected |
|---|---|---|---|
| 1 | `FOR`, `-`, length 12, 17 years, 32 per second, 64 nodes; factory for node 5 | `Identity.Factory.Tests.cs` | `FOR-` + 8 Crockford characters; unique, ordered; reads back with node 5 (US1-1) |
| 2 | Options too small, e.g. `FOR`, `-`, length 8 | `Identity.Options.Tests.cs` | Refused: prefix and separator first, 20 bits held, 40 needed, shortest identity 12 (FR-003a, SC-004) |
| 3 | A setter after a factory was created | `Identity.Options.Tests.cs` | Refused: locked (US1-3) |
| 4 | Counter full in one unit; clock moved back | `Identity.Factory.Tests.cs` | Waits for the next unit; no repeat, no earlier identity (US1-4, US1-5) |
| 5 | Clock past `Epoch + Lifetime` | `Identity.Factory.Tests.cs` | Refused, never wrapped (US1-7) |
| 6 | Digits, no prefix, no separator, length 8, recent epoch | `Identity.Alphabets.Tests.cs` | Exactly 8 digits; 1,000 within a second, all distinct; read back equal (US2, SC-003) |
| 7 | Full alphabet and letters only | `Identity.Alphabets.Tests.cs` | Their characters only; unique, ordered, read back; full fits in fewer characters than Crockford (US3) |
| 8 | Crockford text with `i`, `L`, `o`; with `U` | `Identity.Text.Tests.cs` | Read as 1, 1, 0; `U` refused naming it (FR-016) |
| 9 | 1 million identities per alphabet, 4 nodes, 8 threads, a moving clock | `Identity.Factory.Tests.cs` | No duplicate; each node's sorted by creation (SC-001) |
| 10 | Options from in-memory configuration; two named options | `Identity.Services.Tests.cs` | Bound; two kinds of identity side by side (FR-005) |
| 11 | Allocations and time per create, write, read, compare | `Identity.Performance.Tests.cs` | Create allocates the text only; compare and hash nothing; no slower than R15 (SC-005) |

## Documentation check

Following only the README creates 8-digit masked contract numbers and Crockford identities; every
example's output matches what it shows (US4, SC-006).
