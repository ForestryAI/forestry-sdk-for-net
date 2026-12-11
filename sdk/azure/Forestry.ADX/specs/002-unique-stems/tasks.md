# Tasks: Each stem and log once

**Input**: [spec.md](spec.md), [plan.md](plan.md). Paths are relative to `sdk/azure/`.

- [x] T001 Constitution 1.2.0: scripts defining external tables and functions are in scope
- [x] T002 [US1] Test shells in `Forestry.ADX.StanForD/test/KustoTests.cs`, failing until T004
- [x] T003 [US1] **Test review gate**: the developer reviews the shells (C5) (2026-12-07: no objections)
- [x] T004 [US1] The functions group by the columns in plan.md, in `Forestry.ADX.StanForD/kusto/Harvesting.kql` (2026-12-07: done; 41 tests pass)
- [x] T005 [US1] README (what makes two copies the same, and the limits) and CHANGELOG of Forestry.ADX.StanForD (2026-12-07: done)
- [x] T006 The manual check on a real cluster (spec 001, T062) gives the counts in its quickstart (2026-12-11: 6,024 stems and 16,659 logs for 03687424, with StanForD spec 003's grouping, in its T062)
