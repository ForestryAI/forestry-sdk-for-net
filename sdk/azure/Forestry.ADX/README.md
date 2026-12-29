# Forestry ADX

Uploads the telemetries of a document to Azure Blob Storage, where
[Azure Data Explorer](https://learn.microsoft.com/en-us/azure/data-explorer/data-explorer-overview) (ADX) reads them as
external tables. The client never talks to ADX itself. It is named after ADX because ADX decides how the files are laid
out.

Free under the MIT license.

## Install

```bash
dotnet add package Forestry.ADX --prerelease
```

From [nuget.org](https://www.nuget.org/packages/Forestry.ADX); `--prerelease` while the version is a release candidate.

## Quick start

With [Forestry.ADX.StanForD](../Forestry.ADX.StanForD/README.md), uploading a Harvesting or Forwarding document takes one call. Create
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

The client asks the credential for a token once, and again shortly before it expires, through Forestry.Core's
`ForestryBearerTokenPolicy`. Asking per request costs about a second each with the Azure CLI's credential, which
`DefaultAzureCredential` uses on a developer machine.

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
.create external table Stems (MachineUserID:string, StemKey:int, DBH:int, SpeciesGroupName:string, HarvestingCreationTime:datetime)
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
again, unless an identification leaves out the copies ([Leaving out copies](#leaving-out-copies)). Remove them when
querying, by keeping the latest of each. For StanForD's stems, by contract, machine user id and stem key:

```kusto
external_table("Stems")
| summarize arg_max(HarvestingCreationTime, *) by Contract, MachineUserID, StemKey
```

[Forestry.ADX.StanForD](../Forestry.ADX.StanForD/README.md) has functions doing this, for
[Harvesting](../Forestry.ADX.StanForD/README.md#counting-each-stem-and-log-once) and
[Forwarding](../Forestry.ADX.StanForD/README.md#querying-loads-in-adx).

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

Uploading the document again stores only what is missing. With an identification, `Copies` counts the telemetries left
out because they were stored before, beside `Ignored`, those left out by choice, both by type.

A commit whose answer was lost is retried, and may then be reported as `AlreadyUploaded` although this upload stored it.

## Leaving out copies

A later document often repeats telemetries of an earlier one. Give the upload an **identification**, and it keeps a
**manifest** in the container of what it stored, and leaves out what is listed there:

```csharp
public sealed class ReadingIdentification : TelemetryIdentification
{
    public override string Name => "readings";   // the manifests' folder

    public override TelemetryIdentity? Identify(Telemetry telemetry) => telemetry switch
    {
        Reading { Sensor.Length: > 0 } reading => TelemetryIdentity.Identified(
            [reading.Sensor],                                         // scope: a manifest per sensor
            reading.Number.ToString(CultureInfo.InvariantCulture)),   // key: unique within the scope
        _ => null                                                     // no identity: see InvalidIdentity
    };
}
```

```csharp
readings.CreateIdentification = () => new ReadingIdentification();

UploadResult result = (await client.UploadAsync(document, readings)).Value;

foreach ((Type type, long count) in result.Copies)
{
    messages.Add($"{type.Name}: {count} stored before");
}

foreach (UploadedManifest manifest in result.Manifests)
{
    messages.Add($"{manifest.Name}: {manifest.Added} keys added, {(manifest.Saved ? "saved" : "not saved")}");
}
```

The terms, which are easy to mix up:

| Term | What it is | Harvesting example |
|---|---|---|
| Identification | the rule for every telemetry of an upload, with a name | `forestry-ai` |
| Identity | what the rule gives one telemetry: scope, key, fingerprint | contract `03687424`, machine `14136`, stem `139323`, `15:322:430` |
| Scope | which manifest holds the key | a contract and a machine user id |
| Key | what is unique within the scope | the stem key |
| Fingerprint | values that never differ between copies; optional | stem number, diameter, butt log length |
| Identified telemetry, followers | the telemetry the key belongs to, and those stored or left out with it | a stem, and its logs |
| Copy | a telemetry whose key, with its fingerprint, is listed: not stored, counted in `Copies` | the same stem in a later document |

An identification only decides what is stored. It adds nothing to the telemetries: queries see their own columns. A bridge
such as [Forestry.ADX.StanForD](../Forestry.ADX.StanForD/README.md#identifications) has ready-made ones.

### The manifest

Each scope has one manifest, `manifest/{identification}/{scope}.json`. The scope's parts are joined with `-`, and every
character but `a-z`, `A-Z`, `0-9` and `.` is written as its UTF-8 bytes, so two scopes never share a manifest:

```text
manifest/forestry-ai/03687424-Sk=C3=B6rdare=207=2FB.json      scope ["03687424", "Skördare 7/B"]
```

It is plain JSON, readable in the Azure portal:

```json
{"version":1,"identification":"forestry-ai","scope":["03687424","14136"],"keys":{"139323":["15:322:430"],"139324":["16:288:550"]}}
```

| Part | Example | Says |
|---|---|---|
| `version` | `1` | the schema; a newer one than the client knows fails the upload |
| `identification` | `"forestry-ai"` | the rule that wrote it |
| `scope` | `["03687424","14136"]` | the scope, as written |
| `keys` | `"139323": ["15:322:430"]` | each key stored, with the fingerprints seen for it; `[]` without fingerprints |

A key takes about 25 bytes with a fingerprint. In the masked Harvesting samples a scope held 108 to 12,619 stems, 3 KB to
315 KB. A manifest larger than `MaxManifestSize` (16 MiB, about 670,000 keys) fails the upload, naming it.

### Followers

A stem's logs come before the stem. Whichever telemetry of a key comes first, identified or follower, decides for all of
them: store them, or leave them out as copies. The key is recorded once the identified telemetry has come, so a document
cut short before it records nothing, and the next upload stores the key again. Nothing is held back: telemetries are
written as they come.

### A key used again

A machine whose computer was wiped can start its keys again. A listed key with another fingerprint is then a different
telemetry, a **fingerprint mismatch**: by default it is stored and its fingerprint added to the key. Every mismatch writes
the event `FingerprintMismatch` on the event source `Forestry-ADX`, naming the manifest, the key and both fingerprints,
and increments its counter `fingerprint-mismatch`:

```powershell
dotnet-counters monitor --name <process> --counters Forestry-ADX
```

Without a fingerprint, a listed key is always a copy.

### Invalid identities

A telemetry gets no identity when a value its scope or key needs is missing, or the identification has no rule for its
type while the blob definition stores it. A follower whose identified telemetry never comes has none either.
`InvalidIdentity` says what happens:

| `IdentityReaction` | Invalid identity (default `Fail`) | Fingerprint mismatch (default `Set`) |
|---|---|---|
| `Fail` | `InvalidDataException`, nothing committed | `InvalidDataException`, nothing committed |
| `Ignore` | left out, counted in `Ignored` | left out, counted in `Ignored` |
| `Set` | stored, its key not recorded | stored, its fingerprint added |

### Uploads at the same time

A scope is the unit that waits: an upload leases a scope's manifest when the scope's first telemetry comes, and holds it
to the end of the document. A lease lasts 15 seconds and is renewed every 10 seconds, and once more before the commits
and before each save. Different scopes never wait for each other.

**In one client**, uploads of the same scope take their turn in a line, first come, first served: in the order
they reach the scope's first telemetry, which, for documents started together, is not always the order they were
started in ([#230](https://github.com/ForestryAI/forestry-sdk-for-net/issues/230)), and only the upload
whose turn it is calls Blob Storage. The line has no deadline: every upload passes its turn on when it ends, done or
failed, so a document behind many others waits as long as they take, however many there are. Only cancellation ends
that wait. An upload that already holds another manifest waits in the line only up to `MaxManifestWait`, so two uploads
taking two scopes in opposite orders cannot wait for each other forever.

**Between processes** there is no line. An upload whose turn has come, finding the lease held by another process, tries
again after a pause that doubles from 250 ms to 2 s; each wait is drawn at random between half the pause and the whole
pause, so that waiting processes do not try together. It stops reading the document meanwhile. After `MaxManifestWait` (30 s, counted
from its turn) it fails with `TimeoutException` naming the manifest and saying another process held it, nothing
committed.

So, to upload many documents, for example to try analysis out on a new cluster, use **one client** and upload them side
by side, one `UploadAsync` per document. The client reads each document's scope; documents of different scopes go at
the same time, documents of one scope line up:

```csharp
string[] documents = Directory.GetFiles(folder, "*.xml");

await Parallel.ForEachAsync(documents, new ParallelOptions { MaxDegreeOfParallelism = 8 },
    async (file, ct) =>
    {
        await using Stream stream = File.OpenRead(file);
        await client.UploadAsync(stream, readings, ct);   // the client sorts out scopes and lines
    });
```

- **Several processes are safe when each owns whole scopes**, for example one process per contract when a scope is a
  contract and a machine. Uploading one scope from several processes at once is not supported: they compete for the
  lease and one may time out.
- **A pipeline driven by events** (a document's blob is created, an event is queued, a handler uploads it) should hand
  one scope to one consumer at a time, for example with a queue's sessions keyed by the scope (for StanForD documents
  with `forestry-ai`, the contract and the machine user id). Machines send a scope's documents about an hour apart
  ([how often machines send documents](../../../samples/stanford/README.md#how-often-machines-send-documents)), so such
  a pipeline rarely waits at all.
- **Loading many documents to try analysis out**, from creating the resources to deleting them, is walked through in
  the upload sample's [setup guide](../../../samples/stanford/upload/README.md).

### The order of saving

Blobs are committed first, then each manifest is saved, then every lease is released. So a failure can store a telemetry
twice, never lose one:

| Fails | Blobs | Manifest | Next upload of the document |
|---|---|---|---|
| before the commits, cancelled, a lease lost | none committed | as it was | stores everything |
| a commit | the others committed | not saved | stores everything again: duplicates of the committed blobs |
| the save | all committed | not saved | stores everything again: duplicates |
| the release | all committed | saved | the lease expires in 15 seconds |

`UploadResult.Manifests` says which manifests were saved. Every manifest and lease call needs the same role as the blobs.

## Where an upload's time goes

`UploadResult.Timings` gives the time an upload spent in each phase, measured on the client. The phases add up to
`Total`, so the largest says where to look:

| Phase | What it is | A large value points to |
|---|---|---|
| `DocumentWait` | waiting for the turn behind this client's other uploads of the same scope | documents of one scope uploaded together; nothing is slow |
| `IdentificationContention` | waiting while another process holds the manifest | another process uploading the same scope |
| `IdentificationLoad` | reading the manifests | large manifests, Blob Storage |
| `MetricSerialization` | reading the document and writing telemetries: the rest | the document's size, the deserialization |
| `MetricUploads` | sending blocks, summed | Blob Storage, the network |
| `MetricCommit` | committing the blobs | Blob Storage |
| `IdentificationSave` | saving the manifests; zero when none is saved | large manifests, Blob Storage |
| `IdentificationRelease` | releasing the leases | Blob Storage |

Without an identification, `DocumentWait` and the identification phases are zero.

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
            return null;   // ignored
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
| `UploadOptions.CreateIdentification` | none | The identification of each upload; none stores every telemetry |
| `UploadOptions.InvalidIdentity` | `Fail` | What happens to a telemetry without an identity |
| `UploadOptions.FingerprintMismatch` | `Set` | What happens to a listed key with another fingerprint |
| `UploadOptions.MaxManifestWait` | 30 s | How long an upload waits, from its turn, for a manifest another process holds; also the most an upload already holding a manifest waits in the client's line |
| `UploadOptions.MaxManifestSize` | 16 MiB | The largest manifest read |
| `AzureDataExplorerClientOptions.RetryPolicy` | Forestry.Core's | How calls are retried |

Sizes count JSON Lines before compression.

## Planned

- **Reading manifests forward only**, keeping less of a large manifest in memory
  ([#216](https://github.com/ForestryAI/forestry-sdk-for-net/issues/216)).
- **Larger blobs.** Each blob holds one document's telemetries, typically tens of kilobytes compressed. ADX prefers far
  larger files, so joining them comes later.
- **Parquet**, and JSON Lines without compression for reading blobs as they are.

## Tests

```powershell
dotnet test sdk/azure/Forestry.ADX/Forestry.ADX.slnx
```

No test uses the network: Blob Storage is in memory. Every C# example in this README is a test, which also checks that the
README shows it as tested.
