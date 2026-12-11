# Forestry ADX StanForD

Uploads StanForD documents to Azure Blob Storage for Azure Data Explorer (ADX) in one call. It joins
[Forestry.ADX](../Forestry.ADX/README.md), which uploads, and
[Forestry.StanForD.Harvesting](../../stanford/Forestry.StanForD.Harvesting/README.md), which reads the documents.
Harvesting documents come first.

Free under the MIT license. Not on nuget.org yet.

## Quick start

```csharp
AzureDataExplorerClient client = new(
    new Uri("https://account.blob.core.windows.net/telemetries"),   // the container
    new DefaultAzureCredential());
```

```csharp
using FileStream document = File.OpenRead(path);
ClientResult<UploadResult> result = await client.UploadHarvestingAsync(document);

foreach (UploadedBlob blob in result.Value.Blobs)
{
    Console.WriteLine($"{blob.ResponseType}: {blob.Name}, {blob.Count} telemetries");
}
```

A file is only an example: any `Stream` or `PipeReader` works. Access, results, and reading the blobs in ADX are described
in [Forestry.ADX's README](../Forestry.ADX/README.md).

## What the preset sets

| Setting | Value |
|---|---|
| Telemetries | stems and logs |
| Folder | `stem` or `log`, then `year=…/month=…/day=…/contract=…` |
| Date | the document's creation date, in UTC |
| Contract | the operational contract number, digits only ([Contract numbers](#contract-numbers)) |
| Blob name | `{machine user id}-{document's creation time}-{first stem key}.jsonl.gz` |
| Block size | 4 MiB |
| Target size | 100 MiB |

[Blob names](../Forestry.ADX/README.md#blob-names) says what each part of a name is for, and why a name is not safe against
duplicates.

## Counting each stem and log once

Harvesters send the same stems again in later documents, and every copy is stored. The script
[`kusto/Harvesting.kql`](kusto/Harvesting.kql) creates external tables over the uploaded blobs, with all their columns, and
two functions that keep only the copy from the latest document:

```kusto
UniqueStems()
| where Contract == "03700739"
| summarize Stems = count() by SpeciesGroupName
```

`UniqueLogs()` does the same for logs. Two copies are the same when these named columns are equal:

| | Same stem | Same log |
|---|---|---|
| Identity | contract number, machine user id, stem key | the stem's, and the log key |
| Check | stem number, diameter (`DBH`), species group | stem number, length, butt and top diameter over bark |

This is the Forestry AI interpretation of a stem's identity, not StanForD's `Id` (the machine key and the stem key): the
functions group by named columns, never by `Id`, so what `Id` is made of does not change the counts. The tables also hold
`MachineKey` and `MachineOwnerID`, and on stems the tree's position when felled (`AttachmentCenterLatitude`,
`AttachmentCenterLongitude`, `AttachmentCenterAltitude`), for other interpretations and queries.

A machine whose computer was wiped can start its stem keys again. The check then tells two stems with the same key apart,
because copies of a stem never differ in those values, while different stems rarely match in all of them. Position and
volumes are left out on purpose: they differ slightly between copies of the same stem, from rounding.

Limits:

- Two different stems with the same key, stem number, diameter and species group count as one, and only the later is
  kept. In a simulated wipe of the masked samples (half of each machine's stems given the other half's keys and stem
  numbers), 0.22% of the stems and none of the logs were lost this way.
- A stem corrected in a later document, such as given another species group, is counted twice.
- No sample is known to come from a wiped computer, so the check rests on the simulation.

The external tables were run against a real cluster on 2026-12-07, with the masked documents of the
[samples](../../../samples/stanford/README.md#running-the-upload-sample): the counts and partition pruning were as expected.
They were run again on 2026-12-11 with the columns and grouping above, and gave the same counts.

## Adjusting the preset

```csharp
AzureDataExplorerClientOptions options = new AzureDataExplorerClientOptions().AddHarvesting(harvesting =>
{
    harvesting.TargetSize = 500L * 1024 * 1024;   // bytes of JSON Lines, before compression
});
```

Give the options to the client; `UploadHarvestingAsync` uses them. Everything not adjusted keeps its value.

## Machine names

A person names the machine, so its name can hold characters a blob name cannot. In the blob's name, letters lose their
marks and other characters become `-`: `Skördare 7/B` becomes `Skordare-7-B`. The uploaded stems and logs keep the real
name.

A contract number is not changed this way: it must be digits ([Contract numbers](#contract-numbers)).

## Contract numbers

Every stem and log needs an operational contract number made of digits (0-9), or the upload fails with
`InvalidDataException` naming the stem or log:

- **Why a contract**: the blobs are partitioned by contract, and the Forestry AI interpretation above counts stems
  within one.
- **Why digits**: StanForD gives the contract number no form or length; it is a string, and optional. This package
  serves the Swedish market, where the operational contract is a number. Digits need no encoding, so the folder's
  `contract=` segment, the `Contract` partition column and each stem's `OperationalContractNumber` are always equal,
  leading zeros included, and a query filtering on one finds the others.

A document from outside that market, with letters or no contract, is read as written by
[Forestry.StanForD.Harvesting](../../stanford/Forestry.StanForD.Harvesting/README.md); only uploading it here fails.

## Later

Forwarding and Quality documents, once StanForD packages of their own read them.

## Tests

```powershell
dotnet test sdk/azure/Forestry.ADX.StanForD/Forestry.ADX.StanForD.slnx
```

The tests upload the repository's masked samples to a Blob Storage in memory. Every C# example in this README is a test.
