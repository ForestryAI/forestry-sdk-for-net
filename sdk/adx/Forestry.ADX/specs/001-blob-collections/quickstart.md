# Quickstart: validating spec 001

## What a user writes

```csharp
var options = new AzureDataExplorerClientOptions().AddHarvesting();   // optional: adjusts the preset
var client = new AzureDataExplorerClient(
    new Uri("https://<account>.blob.core.windows.net/<container>"),
    new DefaultAzureCredential(),
    options);

await using FileStream document = File.OpenRead(path);                 // a file is just a stream
ClientResult<Upload> result = await client.UploadHarvestingAsync(document);

foreach (UploadedCollection collection in result.Value.Collections)
{
    Console.WriteLine($"{collection.Outcome} {collection.BlobName} ({collection.Count})");
}
```

## Automated

```powershell
dotnet test sdk/adx/Forestry.ADX/Forestry.ADX.slnx
dotnet test sdk/adx/Forestry.ADX.StanForD/Forestry.ADX.StanForD.slnx
dotnet test sdk/adx/Forestry.ADX/test/Forestry.ADX.Tests.csproj --filter Category=Performance
```

No network: Blob Storage is the in-memory fake (research R13).

## By hand, once, before the spec is Implemented (SC-003)

1. Upload a few masked Harvesting samples to a test container with `DefaultAzureCredential`.
2. In ADX, create the external table from the README's layout section over that container.
3. Check that `external_table("…") | count` equals the stems uploaded, that a query filtered on a day and a
   contract reads only that partition, and that the `.jsonl.gz` blobs (gzip member per block) are read.
4. Upload one sample again and check it is reported as `AlreadyUploaded` and the blob unchanged.
