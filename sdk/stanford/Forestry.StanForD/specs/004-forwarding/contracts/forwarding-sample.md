# Contract: the Forwarding sample

`samples/stanford/forwarding/`, run from the repository root:

```powershell
dotnet run --project samples/stanford/forwarding/src
```

- **Reads** every masked Forwarding document in `samples/stanford/documents/`. Options as Harvesting's sample:
  `--documents <folder>`, `--contract <masked number>` and `--output <folder>`.
- **Writes** `out/partial-loads.jsonl` and `out/object-ends.jsonl` (ignored by git), copies included, as a client would
  send them.
- **Prints** one block per landing, copies removed: by `Id` for partial loads, by `Id` and contract for ends (R52).

```text
Contract 03687424, landing 1
  coordinates:     51, -26
  road condition:  not filled in
  forwarding:      no end date
  volumes from:    Manual estimation by operator

  DeliveryInfo   DeliveryDestination     m3   trips   latest unloading
  921-0          -                     15.0       1   2026-01-29 17:55

  Missing: landing name, road condition, destination of 1 delivery
```

- **Road condition as written**, also `----`; one without a letter or digit is listed as missing too.
- **A partial load without volume** is not 0: the missing line says how many the sums lack.
- **The whole text** for a clean checkout is `samples/stanford/forwarding/test/Expected/checkout.txt`.
- **Explains once, before the first landing**: "DeliveryInfo is free text in StanForD. In Sweden it usually holds the
  assortment code, the goods that are traded." The columns keep StanForD's names, as the members do (FR-012). The
  sample's README says the same, with the source.
- **Ends with** totals: documents, partial loads read, partial loads without copies, trips, landings. For the committed
  samples 217, 5,755, 371, 242 and 6.
- **A landing described differently** in different documents shows the latest value that is not empty.
- **Exit code**: 0; 1 with the document's name when one cannot be read, or when none is found; 2 for a wrong option.

Copies are removed in memory, which is fine for a sample. The text says it is no way to do it for real data.
