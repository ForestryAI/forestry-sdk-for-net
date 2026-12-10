# Quickstart: validating spec 001

## What a user writes

```csharp
var options = new AzureDataExplorerClientOptions().AddHarvesting();   // optional: adjusts the preset
var client = new AzureDataExplorerClient(
    new Uri("https://<account>.blob.core.windows.net/<container>"),
    new DefaultAzureCredential(),
    options);

await using FileStream document = File.OpenRead(path);                 // a file is just a stream
ClientResult<UploadResult> result = await client.UploadHarvestingAsync(document);

foreach (UploadedBlob blob in result.Value.Blobs)
{
    Console.WriteLine($"{blob.ResponseType} {blob.Name} ({blob.Count})");
}
```

## Automated

```powershell
dotnet test sdk/azure/Forestry.ADX/Forestry.ADX.slnx
dotnet test sdk/azure/Forestry.ADX.StanForD/Forestry.ADX.StanForD.slnx
dotnet test sdk/azure/Forestry.ADX/test/Forestry.ADX.Tests.csproj --filter Category=Performance
```

No network: Blob Storage is the in-memory fake (research R13).

## By hand, once, before the spec is Implemented (SC-003)

1. In the shell used, narrow `DefaultAzureCredential` to the one source you have (research R17), e.g.
   `$env:AZURE_TOKEN_CREDENTIALS = 'AzureCliCredential'` after `az login`, or `'VisualStudioCredential'`.
2. Upload the masked documents of one contract to an empty test container, with an identity holding Storage Blob Data
   Contributor on it, using the [upload sample](../../../../../samples/stanford/README.md#running-the-upload-sample):
   `dotnet run --project samples/stanford/upload/src -- --container <url> --contract 03687424 --count 20`.
   Steps 5 and 6 run it again.
3. In ADX, put the container's URL in
   [`Harvesting.kql`](../../../Forestry.ADX.StanForD/kusto/Harvesting.kql) and run its commands one by one, with an
   identity holding Storage Blob Data Reader on the container.
4. Check the counts below. They also show that ADX reads the `.jsonl.gz` blobs (gzip member per block) in full.

   | Query | 20 documents (local `.gz` files) |
   |---|---|
   | `external_table("Stems") \| count` | 54,684 |
   | `UniqueStems() \| count` | 6,024 |
   | `external_table("Logs") \| count` | 164,800 |
   | `UniqueLogs() \| count` | 16,659 |

   A clone without the local `.gz` files has one document per contract, so its counts are smaller.

   Then upload `--contract 03700739` too, and check that `UniqueStems() | where Contract == "03700739" | count` gives 108
   and reads only that contract's blobs (the query's statistics show how many).
5. Upload one sample again and check it is reported as `AlreadyUploaded` and the blob unchanged.
6. Upload with an identity without that role (e.g. one with only Owner or Contributor): the upload
   throws with `403 AuthorizationPermissionMismatch` and the role hint, and nothing is committed.
