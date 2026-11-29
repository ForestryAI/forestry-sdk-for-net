# Contract: the masking tool (`samples/stanford/masking`)

Run on the developer's machine only. No real value is written into the repository, except masked
documents into `samples/stanford/documents/`.

```bash
dotnet run --project samples/stanford/masking/src -- \
  --staging <staging folder> --local <local folder> --contracts <staging folder name> [<…>] \
  [--output samples/stanford/documents]
```

| Option | Meaning |
|---|---|
| `--staging` | the staging folder: one folder per contract, split into `harvesting`, `forwarding`, `harvesting-quality` |
| `--local` | the local folder holding `mapping.json`; created if missing (R11) |
| `--contracts` | the staging folders to mask (named only here, never committed) |
| `--output` | where masked documents go; default `samples/stanford/documents` |

**Outputs**: per contract, `documents/<masked contract>/<message>/`, gzip documents named by creation
time, one plain XML per message (R15); the mapping extended; a summary per contract: documents masked,
refused (with the element and its path), skipped.

**Refuses**: an element or attribute without a rule (the document, naming it, FR-014); an output folder
inside the staging folder, or a staging or local folder inside the repository (S1); a document that does
not load.

**Exit code**: 0 when every document was masked, 1 when any was refused or failed.
