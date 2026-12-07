# Forestry ADX StanForD

Uploads StanForD documents to Azure Blob Storage for Azure Data Explorer (ADX) in one call. It joins
[Forestry.ADX](../Forestry.ADX/README.md), which uploads, and
[Forestry.StanForD](../../stanford/Forestry.StanForD/README.md), which reads the documents. Harvesting documents come
first.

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
| Contract | the operational contract number |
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

`UniqueLogs()` does the same for logs. Two copies are the same stem when their contract number, machine user id and stem
key are equal. A machine whose computer was wiped can use a stem key again, and then only the later stem is kept; telling
them apart by position is planned ([#189](https://github.com/ForestryAI/forestry-sdk-for-net/issues/189)).

The script was run against a real cluster on 2026-12-07, with the masked documents of the
[samples](../../../samples/stanford/README.md#running-the-upload-sample): the counts and partition pruning were as expected.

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

A contract number with such characters fails the upload instead, because queries filter on it.

## Later

Forwarding and Quality documents, once Forestry.StanForD reads them.

## Tests

```powershell
dotnet test sdk/adx/Forestry.ADX.StanForD/Forestry.ADX.StanForD.slnx
```

The tests upload the repository's masked samples to a Blob Storage in memory. Every C# example in this README is a test.
