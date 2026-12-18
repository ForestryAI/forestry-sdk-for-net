# Quickstart: validating spec 004

Run from the repository root. Tests on whole documents read the committed masked samples, or the folder
`STANFORD_FPR_FOLDER` names. Needs the .NET SDK in `global.json`.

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
dotnet test samples/stanford/Forestry.Samples.StanForD.slnx
```

```powershell
dotnet run --project samples/stanford/forwarding/src
```

## Scenarios

| # | Scenario | Expected | Spec |
|---|---|---|---|
| 1 | Read all masked Forwarding documents with the defaults | 217 documents, 5,755 partial loads, 371 distinct `Id`s, 242 distinct pairs of machine and load key, no failure | SC-001 |
| 2 | Compare every copy of a partial load | Equal, except members describing the document | FR-004 |
| 3 | Group without copies by contract, landing, `DeliveryInfo` and `DeliveryDestination` | 45 groups | SC-002 |
| 4 | Count missing values in the 371 | Volume over bark 265, coordinates 55, all `null`; 18 volumes under bark are 0 | SC-003 |
| 5 | Read the ends | 5, on 5 contracts; a document with an end date and no loads gives one too | SC-004, US3 |
| 6 | An 18-digit load key | Every digit in the member and the `Id` | FR-003 |
| 7 | Harvesting's `Id`s and tests | Unchanged; only the tests listing public types differ | SC-006 |
| 8 | An undefined landing, delivery, object or operator | Fails, naming the key | FR-013 |
| 9 | An unknown volume category, with both settings | Fails naming it, or ignored; on no member | FR-014 |
| 10 | One document with 1 and 100 times as many loads (`Category=Performance`) | No more live memory | SC-007 |
| 11 | A harvesting document read as Forwarding, and the reverse | No metrics | edge case |
| 12 | `AddForwarding` and `AddHarvesting` on one options object | Throws at once, saying why | R44 |
| 13 | Units | `m3` and `kg` on all 371 | R50 |
| 14 | One machine with object key 1 on two contracts | Two ends with the same `Id` and different contracts; both remain when copies are removed by both | R52 |
| 15 | After masking again: `DeliveryInfo` against Harvesting's `ProductInfo`, per contract | 366 of 371 match; nothing but `DeliveryInfo` differs from the earlier samples | SC-005, R48 |

## Documentation check

The doc comments of `DeliveryInfo` and `RoadCondition`, the README and the sample tell what StanForD says from how the
Swedish market uses the field (FR-012).

Follow the new package's README on a clean checkout. The warning about copies comes before the first sum (FR-017), the
open questions U1-U10 are listed (FR-018), and every command and snippet works as printed.
