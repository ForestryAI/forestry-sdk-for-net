# Contract: the Harvesting sample (`samples/stanford/harvesting`)

```bash
dotnet run --project samples/stanford/harvesting/src -- [--cap <n>] [--contract <masked number>] [--output <folder>]
```

| Option | Default | Meaning |
|---|---|---|
| `--cap` | 10,000 | the most telemetries (stems plus logs) written in all |
| `--contract` | every contract | one masked contract folder under `samples/stanford/documents/` |
| `--output` | `samples/stanford/harvesting/out/` (git-ignored) | where `stems.jsonl` and `logs.jsonl` go |

**Behaviour**: reads the masked Harvesting documents (`*.hpr.gz`, `*.hpr.xml`, oldest first) with
`new DeserializeXmlOptions().AddHarvesting()`; writes with `new SerializeJsonLinesOptions().AddHarvesting()`;
a stem and its logs are written together, only when they fit under the cap; then it stops (R19).

**Prints**: documents read, stems and logs written, the two files, and whether the cap stopped it.

**Exit code**: 0; 1 when no masked Harvesting document is found.
