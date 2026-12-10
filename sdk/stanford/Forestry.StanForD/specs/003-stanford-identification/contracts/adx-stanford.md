# Contract: Forestry.ADX.StanForD changes (FR-009, FR-022 to FR-024; R32)

Outside this silo's scope (Forestry.ADX constitution 1.2.0 governs the bridge); kept in this spec so `Id` and the
functions change together.

## External tables (`kusto/Harvesting.kql`)

`Stems` and `Logs` gain two columns, as uploaded (checked by `KustoTests`):

```kusto
    MachineKey:string,
    MachineOwnerID:string,
```

`Stems` also gains the tree's position when felled (FR-025, R37), beside `BaseMachineLatitude` and the others:

```kusto
    AttachmentCenterLatitude:real,
    AttachmentCenterLongitude:real,
    AttachmentCenterAltitude:real,
```

Partitions unchanged: `partition by (Day:datetime, Contract:string)`, `pathformat=(... "/contract=" Contract)`.

## Functions

```kusto
// The Forestry AI interpretation, not StanForD's Id: contract, machine user id and stem key, checked by stem number,
// diameter and species group. The copy from the latest document is kept.
UniqueStems() {
    external_table("Stems")
    | summarize arg_max(HarvestingCreationTime, *) by Contract, MachineUserID, StemKey, StemNumber, DBH, SpeciesGroupKey
}

UniqueLogs() {
    external_table("Logs")
    | summarize arg_max(HarvestingCreationTime, *) by Contract, MachineUserID, StemKey, LogKey, StemNumber, MachineLength, MachineDiameterButtOverBark, MachineDiameterTopOverBark
}
```

Counts for contract 03687424 stay 6,024 stems and 16,659 logs (SC-004).

## Blob definition (`HarvestingBlobDefinition`)

| Input | Result |
|---|---|
| stem or log with a contract of digits | `stem/year=…/month=…/day=…/contract={contract}/…`, as today; nothing encoded |
| stem or log with an empty contract | `InvalidDataException`: "{Stem 619254} has no contract: Forestry.ADX.StanForD partitions blobs by contract, and the Forestry AI interpretation needs one." |
| contract holding anything but digits (e.g. `A/B`, `03-687`) | `InvalidDataException`: "{Stem 619254} has contract "…", but Forestry.ADX.StanForD needs a contract made of digits." |

The README says why: StanForD does not define the contract number's form; Forestry.ADX.StanForD serves the Swedish
market, where it is digits, and keeps path, partition column and telemetry equal (FR-024).
