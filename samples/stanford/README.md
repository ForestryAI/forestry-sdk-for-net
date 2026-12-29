# StanForD samples

Real-shaped StanForD 2010 documents, masked so that no device, actor, contract or place can be
identified, and the tool that masks them. They show what the SDK was first built for: the documents
harvesters and forwarders write, and the stem and log telemetries the SDK reads from them.

| Folder | What it holds |
|---|---|
| [`documents/`](documents) | Masked documents: one folder per contract, one folder per message |
| [`masking/`](masking) | The masking tool, run on the developer's machine against real documents that never enter the repository |
| [`harvesting/`](harvesting) | A sample turning the masked Harvesting documents into stem and log telemetries as JSON Lines (StanForD spec 002, User Story 3) |
| [`forwarding/`](forwarding) | A sample printing what was put at each landing in the masked Forwarding documents, and what is missing (StanForD spec 004, User Story 4) |
| [`upload/`](upload) | A sample uploading the masked Harvesting or Forwarding documents to Azure Blob Storage, for Azure Data Explorer (ADX) to read |

## StanForD and its messages

StanForD 2010, maintained by Skogforsk, is the standard Nordic forest
machines use to report their work. Each message is an XML document; the samples hold three:

| Message | File | Written by | What it reports |
|---|---|---|---|
| Harvested production | `.hpr` | a harvester | every stem cut and every log cut from it: species, diameters, lengths, volumes, position |
| Forwarded production | `.fpr` | a forwarder | the loads carried from the forest to the roadside: volumes, landings, deliveries |
| Harvesting quality control | `.hqc` | a harvester | control measurements of stems and logs against the machine's own, and its calibrations |

## Layout

```text
documents/<masked contract>/
├── harvesting/<yyyy-MM-dd-HHmm>.hpr.xml
├── forwarding/<yyyy-MM-dd-HHmm>.fpr.xml
└── harvesting-quality/<yyyy-MM-dd-HHmm>.hqc.xml
```

A contract's folder is its masked contract number, 8 digits made by
[Forestry.Raindrop](../../sdk/raindrop/Forestry.Raindrop); a document's name is its creation time as
written in it.

**Only one document per message is committed**: the smallest of each message folder, as plain XML, so it
can be read in a browser. Masking also writes every document of the contract compressed (`.gz`); those
are ignored by git and stay on the developer's machine, where local runs of the tests and of the
Harvesting and Forwarding samples read whole contracts. The smallest document shows the structure; fewer documents
derived from real ones are published.

## What masking does

Masking works from an allow-list, [`masking/src/rules.json`](masking/src/rules.json): every element and
attribute a document holds needs a rule, or the whole document is refused, naming the element and its
path. An element StanForD adds later is never copied by accident.

| Rule | What happens | For example |
|---|---|---|
| `keep` | kept as written | keys, measurements, dates, species, products, how a stem was processed, machine make and model, software |
| `contract` | a new 8-digit number from Forestry.Raindrop | `ContractNumber` |
| `label:<Kind>` | a numbered label of its kind: `Business 2`, `LastName 4`, `Object 1`, `Delivery 3` | names of people, businesses, forest objects, places and deliveries; addresses; modification authors |
| `code` | another value of the same shape: each digit another digit, each letter another letter | user ids, business ids, machine serials and registration plates |
| `guid` | a new GUID written the same way; a value that is not a GUID (most real machine keys are 18 digits) is masked like a `code` | `MachineKey`, `SessionId` |
| `email` | `person<n>@example.com` | `Email` |
| `phone` | a number in the range Sweden reserves for fiction, `+46 70 174 06 05` to `99` | `Phone`, `Fax` |
| `coordinates` | moved and turned, see below | `StemCoordinates`, `LocationCoordinates`, `TrackCoordinates` |
| `names` | kept, but a business's or delivery's name in it is replaced by its label | `ProductName`, `ProductUserID` |
| `remove` | removed | see below |

The same real value always gets the same mask, across documents and across runs, so keys between
documents still line up: the contract in a Harvesting document is the same masked number as in its
Forwarding documents.

**Geography.** Each forest object's coordinates are moved together, onto open water in the North
Atlantic (45-55°N, 20-35°W), and turned by an angle of their own; altitudes are shifted. Distances
between stems stay true to within centimetres, but the shape no longer lines up with a map of the real
land. The number of decimals is kept.

**Trimmed.** Removed because they hold nothing a stem or log telemetry needs, and to keep the documents
small:

- Sender's own `Extension` elements;
- `SpeciesGroupDefinition/Grades` and `SpeciesGroupDefinition/ButtEndProfileExtrapolation`;
- `ClassifiedProductDefinition/DiameterDefinition`, `LengthDefinition` and `ProductMatrixes`;
- the bark function's site `Latitude`, which would give away where the harvest was.

Some of these are required by the StanForD schema, so **the samples are not schema-valid StanForD
documents**; the SDK reads them all the same.

## How often machines send documents

How often a harvester or forwarder sends a document, and how far apart, is not information in circulation in the
forestry industry. It decides how an ingestion pipeline is built: a scope whose documents come an hour apart never
waits for itself, while a burst of one scope's documents lines up in the upload client
([Forestry.ADX](../../sdk/azure/Forestry.ADX/README.md)). The tables below measure the masked contracts' documents by
their creation times.

- **A scope** is a document's contract and machine user id, as the upload client's manifests. A gap is the time
  between two consecutive documents of one scope.
- **Sent is not worked.** A creation time is when the machine wrote the document, not when it worked; work time is in
  StanForD's operational monitoring (MOM) documents, not measured here.
- **A narrow picture**: a few contracts over a few months. Production peaks around midday, rising from 08 and slowing
  from 16, but goes on at all hours, so the tables give only morning (06-12), afternoon (12-18) and off-hours (18-06),
  by the hour written in the document (the machine's own time).
- **Measured, not copied**: `dotnet run --project samples/stanford/transfers/src -- --update` measures again and
  rewrites the tables here and in the StanForD READMEs; a test fails when a table and the measurement disagree. It
  runs where the whole contracts are (see Layout), and is skipped elsewhere.

<!-- transfers:harvesting -->
Harvesting (`hpr`): 246 documents of 9 contracts, January to April 2026. A sample of the masked documents in this repository, not an industry average. To measure again: `dotnet run --project samples/stanford/transfers/src -- --update`.

| Measure | Value |
|---|---|
| Documents | 246 |
| Scopes (contract × machine) | 9 |
| Contracts with more than one machine | 0 |
| Time between a scope's documents, median | 1.0 h |
| 25th / 75th / 90th percentile | 1.0 h / 3.0 h / 16.1 h |
| Under 1 minute / under 5 minutes | 3 / 5 of 237 |
| Each scope's median | 1.0 h to 6.0 h |
| Sent 06-12 / 12-18 / 18-06 (the machine's time) | 34% / 44% / 22% |
<!-- /transfers -->

<!-- transfers:forwarding -->
Forwarding (`fpr`): 217 documents of 6 contracts, January to April 2026. A sample of the masked documents in this repository, not an industry average. To measure again: `dotnet run --project samples/stanford/transfers/src -- --update`.

| Measure | Value |
|---|---|
| Documents | 217 |
| Scopes (contract × machine) | 6 |
| Contracts with more than one machine | 0 |
| Time between a scope's documents, median | 49 min |
| 25th / 75th / 90th percentile | 9 min / 1.7 h / 8.3 h |
| Under 1 minute / under 5 minutes | 52 / 52 of 211 |
| Each scope's median | 0 min to 6.0 h |
| Sent 06-12 / 12-18 / 18-06 (the machine's time) | 35% / 45% / 19% |
<!-- /transfers -->

<!-- transfers:harvesting-quality -->
Harvesting quality (`hqc`): 52 documents of 8 contracts, January to April 2026. A sample of the masked documents in this repository, not an industry average. To measure again: `dotnet run --project samples/stanford/transfers/src -- --update`.

| Measure | Value |
|---|---|
| Documents | 52 |
| Scopes (contract × machine) | 8 |
| Contracts with more than one machine | 0 |
| Time between a scope's documents, median | 1.8 h |
| 25th / 75th / 90th percentile | 1 min / 23.6 h / 47.7 h |
| Under 1 minute / under 5 minutes | 13 / 15 of 44 |
| Each scope's median | 0 min to 26.5 h |
| Sent 06-12 / 12-18 / 18-06 (the machine's time) | 27% / 62% / 12% |
<!-- /transfers -->

## Running the Harvesting sample

The Harvesting sample reads the masked Harvesting documents with Forestry.StanForD, oldest first by the creation
time in each document, and
writes their stems and logs as JSON Lines, one file per telemetry type, up to a cap on telemetries:

```powershell
dotnet run --project samples/stanford/harvesting/src
dotnet run --project samples/stanford/harvesting/src -- --cap 100 --contract <masked contract>
```

| Option | Default | What it does |
|---|---|---|
| `--cap <n>` | 10,000 | The most telemetries, stems and logs together, written in all. A stem and its logs are written together or not at all, so the run stops at the first stem that does not fit. |
| `--contract <masked contract>` | every contract | Only that masked contract's documents, by its folder name under `documents/`. |
| `--output <folder>` | `samples/stanford/harvesting/out/` (ignored by git) | Where `stems.jsonl` and `logs.jsonl` go. |
| `--documents <folder>` | `samples/stanford/documents/` | The folder of masked contracts to read. |

It prints how many documents it read, how many stems and logs it wrote, the two files, and whether the
cap stopped it. The exit code is 0, or 1 when no masked Harvesting document is found. A clone holds only
the committed plain XML documents; on the developer's machine the compressed whole contracts are read
too, and a plain XML with a `.gz` twin is read once.

A document repeats the previous document's last stem, so that stem is written twice, with the same
`MachineKey` and `StemKey`; removing duplicates is left to the reader. How far those keys can be trusted is in
Forestry.StanForD's README, "Identification".

## Running the Forwarding sample

The Forwarding sample reads the masked Forwarding documents and prints, for each landing, which deliveries were put
there, how much, and which facts the documents leave out:

```powershell
dotnet run --project samples/stanford/forwarding/src
dotnet run --project samples/stanford/forwarding/src -- --contract <masked contract>
```

| Option | Default | What it does |
|---|---|---|
| `--contract <masked contract>` | every contract | Only that masked contract's documents, by its folder name under `documents/`. |
| `--output <folder>` | `samples/stanford/forwarding/out/` (ignored by git) | Where `partial-loads.jsonl` and `object-ends.jsonl` go. |
| `--documents <folder>` | `samples/stanford/documents/` | The folder of masked contracts to read. |

- **The files keep the copies**, as a client would send them; the printed text removes them by
  `MachineKey`, `LoadKey` and `PartialLoadKey`. It does so in memory, which is no way to do it for real data.
- **`DeliveryInfo` is free text in StanForD.** In Sweden it usually holds the assortment code, the goods that are traded
  (Skogforsk, *Introduction to StanForD 2010*, appendix 3). The samples' codes are masked, so they do not say what the
  wood is.
- **A clone holds one small document per contract**: 6 documents, 8 partial loads at 5 landings, since one document has
  no loads.

The exit code is 0, 1 when no document is found or one cannot be read, or 2 for a wrong option. What the numbers mean is
in [Forestry.StanForD.Forwarding](../../sdk/stanford/Forestry.StanForD.Forwarding/README.md).

## Running the upload sample

The upload sample sends masked Harvesting documents, or Forwarding ones, oldest first by the creation time in each document, to a Blob
Storage container with
[Forestry.ADX.StanForD](../../sdk/azure/Forestry.ADX.StanForD/README.md). The container must exist, and you
need the role Storage Blob Data Contributor on it; being its Owner is not enough. Sign in first, and name
the sign-in to use:

```powershell
az login
$env:AZURE_TOKEN_CREDENTIALS = 'AzureCliCredential'
dotnet run --project samples/stanford/upload/src -- --container https://<account>.blob.core.windows.net/<container>
```

| Option | Default | What it does |
|---|---|---|
| `--container <url>` | required | The container, without a SAS |
| `--message <message>` | `harvesting` | Which documents: `harvesting`, or `forwarding` for partial loads and object ends |
| `--count <n>` | 5 | The most documents uploaded |
| `--parallel <n>` | 1 | How many documents are uploaded at a time, in one client: documents of one contract and machine still go one after the other |
| `--contract <masked contract>` | every contract | Only that masked contract's documents |
| `--documents <folder>` | `samples/stanford/documents/` | The folder of masked contracts to read |

It prints Blob Storage's response for each blob, what was left out as copies of earlier documents, and each
manifest with how many keys it gained, then how many telemetries of each type this run committed. Run it again and
nothing is committed: every stem, or load, is a copy. Manifests are described in
[Forestry.ADX's README](../../sdk/azure/Forestry.ADX/README.md#leaving-out-copies). It stops at the first document that is refused. The exit code is
0, 1 when there is no document or an upload failed, or 2 for a wrong option.

To load many documents to try out analysis, from creating the resources to deleting them, see
[Loading many documents](upload/README.md).

## Running the masking tool

Real documents stay in a **staging folder** outside every repository, one folder per contract, split by
message:

```text
<staging>/<contract>/harvesting/*.hpr, *.hpr.xml or *.hpr.gz
<staging>/<contract>/forwarding/*.fpr …
<staging>/<contract>/harvesting-quality/*.hqc …
```

Only the files directly in each message folder are read; deeper folders are ignored, and a file of the
wrong message is reported and skipped.

```powershell
dotnet run --project samples/stanford/masking/src -- --staging D:\staging --contracts <contract> <contract>
dotnet run --project samples/stanford/masking/src -- --staging D:\staging --check samples/stanford/documents
```

| Option | What it does |
|---|---|
| `--staging <folder>` | The staging folder. The tool refuses one inside a git repository, so real documents cannot be committed by mistake. |
| `--contracts <name> …` | The contract folders to mask, by their names in the staging folder. Each run rewrites those contracts' masked folders. |
| `--output <folder>` | Where masked documents go; `samples/stanford/documents` by default. It may not be inside the staging folder. |
| `--plain smallest\|none` | `smallest` (the default) also writes each message folder's smallest document as plain XML, the one committed; `none` writes only `.gz`. |
| `--check <folder>` | Instead of masking: checks a folder of masked documents against `mapping.json`'s real values (the deny list) and prints each file holding one, with the kind of value, never the value. Exit code 0 when none is found. |

The exit code is 0 when every document was masked, 1 when any was refused. Run `--check` before
committing: the samples' deny-list test does the same in the tests when `STANFORD_STAGING_FOLDER` names
the staging folder.

## `mapping.json`

Masking keeps every real value it met and the mask it gave it in `mapping.json`, at the top of the
staging folder. **It holds real values, so it never leaves the staging folder and is never committed.**
Each run reads it first and adds to it, which is why a document masked again, or a new document of a
masked contract, gets the same masks.

It is also the place to look to see what masking replaced. An example, with made-up values:

```json
{
  "Values": {
    "ContractNumber": { "10000001": "48213077" },
    "LastName": { "Testberg": "LastName 1", "Provsson": "LastName 2" },
    "Business": { "Exempelskog Entreprenad AB": "Business 1" },
    "MachineKey": { "6f1d2c3b-4a5e-4f60-8a71-92b3c4d5e6f7": "0c8d…" },
    "FileName": { "first.hpr": "2026-01-14-1525.hpr.gz" }
  },
  "Labels": { "LastName": 2, "Business": 1 },
  "Phones": 1,
  "Objects": {
    "ObjectUserID:4200001": { "PivotLatitude": 56.63, "PivotLongitude": 15.19, "Angle": 212.4, "TargetLatitude": 49.8, "TargetLongitude": -27.3, "AltitudeOffset": -118.5 }
  }
}
```

| Section | What it holds |
|---|---|
| `Values` | Per kind, each real value and its mask. The kind is the element's name (`ContractNumber`, `MachineKey`, `BusinessID`), or a label's kind (`Business`, `LastName`, `Delivery`); `FileName` maps each real file name to its masked one. |
| `Labels` | Per label kind, the last number given, so the next new value gets the next label |
| `Phones` | How many fictional phone numbers are taken |
| `Objects` | Per real forest object, how its coordinates were moved: the first coordinate met (the pivot), the angle turned, where the pivot went, and the altitude shift |

The deny list is the `Values` side of this file: every real value of 6 characters or more (numbers only
as whole numbers) must not appear in a masked document or its name. Elements that only name software,
makes, models or codes (`notIdentifying` in `rules.json`) are not read by the check: a masked value that
happens to equal a machine's model there is not a leak. Deleting `mapping.json` starts
afresh: every contract masked after that gets new masks, so delete the old masked folders too.
