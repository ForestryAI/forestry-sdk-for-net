# Contract: the Forwarding sample

`samples/stanford/forwarding/`, run from the repository root:

```powershell
dotnet run --project samples/stanford/forwarding/src
```

- **Reads** every masked Forwarding document in `samples/stanford/documents/`, or the folder given as argument.
- **Writes** `out/partial-loads.jsonl` and `out/object-ends.jsonl` (ignored by git), copies included, as a client would
  send them.
- **Prints** one block per landing, copies removed: by `Id` for partial loads, by `Id` and contract for ends (R52).

```text
Contract <contract> · landing <name, or its key> · <coordinates, or "no coordinates">
  road condition: not filled in
  finished: <end date, or "no end date">

  DeliveryInfo   DeliveryDestination   volume under bark   trips   latest unloading
  <text>         <destination>                      <m3>     <n>   <UTC>

Missing here: road condition, landing name
```

- **Explains once, before the first landing**: "DeliveryInfo is free text in StanForD. In Sweden it usually holds the
  assortment code, the goods that are traded." The columns keep StanForD's names, as the members do (FR-012). The
  sample's README says the same, with the source.
- **Ends with** totals: documents, partial loads read, partial loads without copies, trips, landings. For the committed
  samples 217, 5,755, 371, 242 and 6.
- **A landing described differently** in different documents shows the latest value that is not empty.
- **Exit code**: 0, or 1 with the document's name when one cannot be read.

Copies are removed in memory, which is fine for a sample. The text says it is no way to do it for real data.
