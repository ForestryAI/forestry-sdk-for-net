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
dotnet test sdk/adx/Forestry.ADX/Forestry.ADX.slnx
dotnet test sdk/adx/Forestry.ADX.StanForD/Forestry.ADX.StanForD.slnx
dotnet test sdk/adx/Forestry.ADX/test/Forestry.ADX.Tests.csproj --filter Category=Performance
```

No network: Blob Storage is the in-memory fake (research R13).

## By hand, once, before the spec is Implemented (SC-003)

1. In the shell used, narrow `DefaultAzureCredential` to the one source you have (research R17), e.g.
   `$env:AZURE_TOKEN_CREDENTIALS = 'AzureCliCredential'` after `az login`, or `'VisualStudioCredential'`.
2. Upload a few masked Harvesting samples to a test container, with an identity holding Storage Blob Data
   Contributor on it, using the [upload sample](../../../../../samples/stanford/README.md#running-the-upload-sample):
   `dotnet run --project samples/stanford/upload/src -- --container <url>`. Steps 5 and 6 run it again.
3. In ADX, create the external table from the README's layout section over that container.
4. Check that `external_table("…") | count` equals the stems uploaded, that a query filtered on a day and a
   contract reads only that partition, and that the `.jsonl.gz` blobs (gzip member per block) are read.
5. Upload one sample again and check it is reported as `AlreadyUploaded` and the blob unchanged.
6. Upload with an identity without that role (e.g. one with only Owner or Contributor): the upload
   throws with `403 AuthorizationPermissionMismatch` and the role hint, and nothing is committed.
