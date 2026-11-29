# Contract: the masking tool (`samples/stanford/masking`)

Run on the developer's machine only. No real value is written into the repository, except masked
documents into `samples/stanford/documents/`.

```bash
dotnet run --project samples/stanford/masking/src -- \
  --staging <staging folder> --contracts <contract folder name> [<…>] \
  [--output samples/stanford/documents]
```

| Option | Meaning |
|---|---|
| `--staging` | the staging folder: one folder per contract, split into `harvesting`, `forwarding`, `harvesting-quality`; `mapping.json` at its top, created if missing (R11) |
| `--contracts` | the contract folders to mask, directly under the staging folder (named only here, never committed) |
| `--output` | where masked documents go; default `samples/stanford/documents` |

**Reads** (no recursive search, R11a): `<staging>/<contract>/<message>/*`, the files directly in each
message folder; deeper folders are ignored.

**Outputs**: per contract, `documents/<masked contract>/<message>/`, gzip documents named by creation
time, one plain XML per message (R15); the mapping extended; a summary per contract: documents masked,
refused (with the element and its path), skipped.

**Refuses**: an element or attribute without a rule (the document, naming it, FR-014); an output folder
inside the staging folder, or a staging folder inside the repository (S1); a document that does
not load.

**Exit code**: 0 when every document was masked, 1 when any was refused or failed.
