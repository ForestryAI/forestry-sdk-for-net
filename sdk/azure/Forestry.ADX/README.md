# Forestry ADX

Uploads the telemetries of a document to Azure Blob Storage, where
[Azure Data Explorer](https://learn.microsoft.com/en-us/azure/data-explorer/data-explorer-overview) (ADX) reads them as
external tables. The client never talks to ADX itself. It is named after ADX because ADX decides how the files are laid
out.

Free under the MIT license. Not on nuget.org yet.

## Quick start

With [Forestry.ADX.StanForD](../Forestry.ADX.StanForD/README.md), uploading a Harvesting document takes one call. Create
the client once:

```csharp
AzureDataExplorerClient client = new(
    new Uri("https://account.blob.core.windows.net/telemetries"),   // the container
    new DefaultAzureCredential());
```

Then upload one document at a time, or several at the same time:

```csharp
using FileStream document = File.OpenRead(path);
ClientResult<UploadResult> result = await client.UploadHarvestingAsync(document);

foreach (UploadedBlob blob in result.Value.Blobs)
{
    Console.WriteLine($"{blob.ResponseType}: {blob.Name}, {blob.Count} telemetries");
}
```

The stems and the logs each get a blob:

```text
stem/year=2026/month=02/day=18/contract=03700739/14136-20260218T111259Z-122276.jsonl.gz
log/year=2026/month=02/day=18/contract=03700739/14136-20260218T111259Z-122276.jsonl.gz
```

## Access

The identity uploading needs a role that can write blobs, such as **Storage Blob Data Contributor**, on the container or
its storage account. Owner or Contributor is not enough: those manage the account but cannot write blobs.

Without the role, the upload throws a `ClientResultException` saying `403 AuthorizationPermissionMismatch`, and nothing is
stored. The container must exist. Container URLs carrying a signature (SAS) are not supported.

## How an upload works

```text
document ──> read telemetry by telemetry
                 │
                 ▼
             gather per type and partition      stems of contract A     logs of contract A
                 │                                     │                       │
                 ▼                                     ▼                       ▼
             send each 4 MiB as a block         block 1, block 2 …      block 1, block 2 …      nobody sees them yet
                 │
                 ▼
             document read to its end?   yes ──> commit: the blobs become visible
                                         no  ──> no commit: Azure drops the blocks after a week
```

- **All read, or nothing stored.** A document that cannot be read, or an upload that is cancelled, leaves nothing for ADX
  to see.
- **Memory stays the same** however large the document is: one block per open blob. Reading waits while a block is sent.
- **Calls are retried** with [Forestry.Core](../../core/Forestry.Core/README.md#retries)'s retry policy.

## Reading the blobs in ADX

Blobs are gzip [JSON Lines](https://jsonlines.org/) in folders named `key=value`, the date first. An external table
declares those folders as partitions, so a query for one day reads only that day's blobs:

```kusto
.create external table Stems (Id:string, StemKey:int, DBH:int, SpeciesGroupName:string, HarvestingCreationTime:datetime)
kind=storage
partition by (Day:datetime, Contract:string)
pathformat=("stem/" datetime_pattern("'year='yyyy'/month='MM'/day='dd", Day) "/contract=" Contract)
dataformat=json
(
    h@'https://account.blob.core.windows.net/telemetries;impersonate'
)
with (fileExtension=".jsonl.gz")
```

```kusto
external_table("Stems")
| where Day == datetime(2026-02-18) and Contract == "03700739"
| summarize count() by SpeciesGroupName
```

Columns have the names of the telemetry's members; list the ones you need. With `impersonate`, ADX reads the blobs as the
person asking, who needs the role Storage Blob Data Reader. The command follows Microsoft's
[documentation](https://learn.microsoft.com/en-us/kusto/management/external-tables-azure-storage), and the same
declaration with all columns was run against a real cluster on 2026-12-07.

## Blob names

A Harvesting blob is named `{machine}-{created}-{first stem key}`, and each part has a purpose:

| Part | Example | Says |
|---|---|---|
| Machine user id | `14136` | whose telemetries they are |
| Document's creation time, UTC | `20260218T111259Z` | which document |
| First stem key | `122276` | which of the document's blobs |

The same document sent again gets the same names. Blobs are never overwritten, so nothing is stored twice and the result
says `AlreadyUploaded`.

**A name is not safe against duplicates.** A later document often repeats stems of an earlier one, and those are stored
again. Remove them when querying, by keeping the latest of each `Id`:

```kusto
external_table("Stems")
| summarize arg_max(HarvestingCreationTime, *) by Id
```

For Harvesting, [Forestry.ADX.StanForD](../Forestry.ADX.StanForD/README.md#counting-each-stem-and-log-once) has functions
doing this.

How unique a name is depends on the machine user id. StanForD's identifiers are globally unique only in theory: a machine
user id might be unique within a contract, a stem key is unique per machine, and a log key per stem. Give each
organisation a container of its own.

## Results and failures

Once the whole document is read, its blobs are committed one by one. If one fails, the others are still committed, so the
result says what happened to each:

```csharp
try
{
    ClientResult<UploadResult> result = await client.UploadAsync(document, options);

    foreach (UploadedBlob blob in result.Value.Blobs)
    {
        messages.Add(blob.ResponseType switch
        {
            UploadResponseType.Committed => $"{blob.Name}: {blob.Count} stored",
            UploadResponseType.AlreadyUploaded => $"{blob.Name}: stored before",
            _ => $"{blob.Name}: not stored, {blob.Status} {blob.ErrorCode}"   // upload the document again
        });
    }
}
catch (ClientResultException exception)
{
    messages.Add(exception.Message);   // a block was refused: nothing of the document is stored
}
```

Uploading the document again stores only what is missing.

A commit whose answer was lost is retried, and may then be reported as `AlreadyUploaded` although this upload stored it.

## Documents of your own

Any document that [Forestry.Serialization](../../serialization/Forestry.Serialization/README.md) reads can be uploaded. A
**blob definition** says which folder and blob each telemetry goes to:

```csharp
public sealed class Reading : Telemetry
{
    public string Sensor { get; set; } = string.Empty;

    public long Number { get; set; }

    public DateTimeOffset Time { get; set; }
}

public sealed class ReadingBlobDefinition : BlobDefinition
{
    private Day? _day;

    // called for every telemetry: the same day gives the same instance
    public override BlobPartition? GetPartition(Telemetry telemetry)
    {
        if (telemetry is not Reading reading)
        {
            return null;   // left out
        }

        DateOnly date = DateOnly.FromDateTime(reading.Time.UtcDateTime);
        return _day?.Date == date ? _day : _day = new Day(date);
    }

    private sealed class Day(DateOnly date) : BlobPartition
    {
        public DateOnly Date => date;

        public override string Path { get; } = $"reading/year={date:yyyy}/month={date:MM}/day={date:dd}";

        // tells documents apart: sensor, time and number of the first reading
        public override string GetBlobName(Telemetry first)
        {
            Reading reading = (Reading)first;
            return $"{reading.Sensor}-{reading.Time.UtcDateTime:yyyyMMdd'T'HHmmss'Z'}-{reading.Number}";
        }

        public override long GetSequence(Telemetry telemetry) => ((Reading)telemetry).Number;
    }
}
```

**Upload options** put it together with how the document is read and written:

```csharp
SerializeJsonLinesOptions serialize = new();
serialize.Telemetries.Add<Reading>();

UploadOptions readings = new(CreateDeserializeOptions, serialize)
{
    CreateBlobDefinition = () => new ReadingBlobDefinition()
};

await client.UploadAsync(document, readings);   // keep the options: they serve every document of this kind

static DeserializeOptions CreateDeserializeOptions()
{
    DeserializeXmlOptions deserialize = new();
    deserialize.Telemetries.Add<Reading>();
    return deserialize;
}
```

Paths and names can hold only `a-z`, `A-Z`, `0-9`, `=`, `/`, `-` and `.`. Anything else fails the upload, and nothing is
stored. To change telemetries before they are uploaded, use a
[policy](../../serialization/Forestry.Serialization/README.md#changing-behavior-with-policies).

## Options

| Option | Default | What it does |
|---|---|---|
| `UploadOptions.BlockSize` | 4 MiB | How much is gathered before it is sent. Each open blob holds up to this much in memory |
| `UploadOptions.TargetSize` | 100 MiB | When a blob is full and the next one starts |
| `AzureDataExplorerClientOptions.RetryPolicy` | Forestry.Core's | How calls are retried |

Sizes count JSON Lines before compression.

## Planned

- **Leaving out repeated telemetries**, with a manifest per machine of what is already stored.
- **Larger blobs.** Each blob holds one document's telemetries, typically tens of kilobytes compressed. ADX prefers far
  larger files, so joining them comes later.
- **Parquet**, and JSON Lines without compression for reading blobs as they are.

## Tests

```powershell
dotnet test sdk/azure/Forestry.ADX/Forestry.ADX.slnx
```

No test uses the network: Blob Storage is in memory. Every C# example in this README is a test, which also checks that the
README shows it as tested.
