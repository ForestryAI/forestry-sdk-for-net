# Forestry ADX StanForD

Uploads StanForD documents to Azure Blob Storage for Azure Data Explorer (ADX) in one call. It joins
[Forestry.ADX](../Forestry.ADX/README.md), which uploads, and
[Forestry.StanForD.Harvesting](../../stanford/Forestry.StanForD.Harvesting/README.md) and
[Forestry.StanForD.Forwarding](../../stanford/Forestry.StanForD.Forwarding/README.md), which read the documents.

The sections up to [Adjusting the preset](#adjusting-the-preset) are about Harvesting; [Forwarding](#forwarding) says what
differs.

Free under the MIT license.

## Install

```bash
dotnet add package Forestry.ADX.StanForD --prerelease
```

From [nuget.org](https://www.nuget.org/packages/Forestry.ADX.StanForD); `--prerelease` while the version is a release candidate.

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
| Identification | `forestry-ai` ([Identifications](#identifications)) |
| Block size | 4 MiB |
| Target size | 100 MiB |

[Blob names](../Forestry.ADX/README.md#blob-names) says what each part of a name is for, and why a name is not safe against
duplicates.

## Identifications

Harvesters send the same stems again in later documents. The preset gives each upload an
[identification](../Forestry.ADX/README.md#leaving-out-copies), so a stem stored before is left out with its logs and
counted in `UploadResult.Copies`. One setting chooses which members identify a
stem, and so what counts as a copy:

| Identification | A stem is its | Manifest per | Fingerprint |
|---|---|---|---|
| `forestry-ai`, the default | contract number, `MachineUserID`, `StemKey` | contract and machine user id | stem number, `DBH`, butt log length |
| `papinet` | `MachineKey`, `ObjectKey`, `StemKey` | machine and object | none |
| `stanford` | `MachineKey`, `StemKey` | machine and 100,000 stem keys | none |

A log is stored or left out with its stem. The key in the manifest is the stem key in all three. The choice changes nothing
about how documents are read or what the blobs hold. Choose another identification for the client:

```csharp
AzureDataExplorerClientOptions options = new AzureDataExplorerClientOptions().AddHarvesting(harvesting =>
{
    harvesting.UseIdentification(HarvestingIdentification.PapiNet);
});
```

A stem or log missing a value its identification needs, such as the machine key for `papinet` and `stanford`, fails the
upload with `InvalidDataException` ([invalid identities](../Forestry.ADX/README.md#invalid-identities)).

### The fingerprint

A machine whose computer was wiped can start its stem keys again. `forestry-ai` then tells a new stem from a copy by
three values that a copy always repeats:

- **Stem number**: the operator's count of the stem.
- **`DBH`**: the diameter at breast height, in millimetres.
- **Butt log length**: the length of the stem's first log, `ButtLogLength` on the stem, as the machine measured it
  (StanForD's M1). Measurements by the operator or a quality controller can differ between documents, so they are left
  out.

The butt log comes before its stem, so it decides for the stem and its logs from the same three values: no log is held
back. A listed stem key with another fingerprint is a likely wipe: the stem is stored, and the event `FingerprintMismatch`
is written ([a key used again](../Forestry.ADX/README.md#a-key-used-again)). In a simulated wipe of the masked samples
(half of each machine's stems given the other half's keys and stem numbers), at least 99.9% of those stems were stored.

`papinet` and `stanford` have no fingerprint: a stem key seen before in their manifest is a copy, so stems felled after a
wipe under a reused key are left out, and nothing says so. Only `forestry-ai` can show a likely wipe.

### Limits

- **One machine per contract** is assumed likely but not confirmed with the industry. `forestry-ai` keeps the machine
  user id in its manifest's name, so a second machine on a contract gets its own manifest either way.
- **Blobs uploaded before identifications** are in no manifest: a later upload stores their stems again, and they have no
  `ButtLogLength`, so `UniqueStems()` counts such a stem twice. Upload into an empty container, or upload the old
  documents again into a new one.
- **A failure can still store a stem twice** ([the order of saving](../Forestry.ADX/README.md#the-order-of-saving)),
  never lose one. The functions below remove those duplicates.

## Counting each stem and log once

Copies left out at upload ([Identifications](#identifications)) are never stored, but a failure, or blobs uploaded
before identifications, can still store a stem twice. The script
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
| Check | stem number, diameter (`DBH`), butt log length | stem number, length, butt and top diameter over bark |

This is the `forestry-ai` identification's, whatever identification the upload used: the functions group by named
columns, so the choice does not change what they count. The tables also hold
`MachineKey` and `MachineOwnerID`, and on stems the tree's position when felled (`AttachmentCenterLatitude`,
`AttachmentCenterLongitude`, `AttachmentCenterAltitude`), for other interpretations and queries.

A machine whose computer was wiped can start its stem keys again. The check then tells two stems with the same key apart,
because copies of a stem never differ in those values, while different stems rarely match in all of them. Position and
volumes are left out on purpose: they differ slightly between copies of the same stem, from rounding.

Limits:

- Two different stems with the same key, stem number, diameter and butt log length count as one, and only the later is
  kept.
- A stem corrected in a later document, such as given another diameter, is counted twice.
- No sample is known to come from a wiped computer, so the check rests on the simulation.

The external tables were run against a real cluster on 2026-12-07, with the masked documents of the
[samples](../../../samples/stanford/README.md#running-the-upload-sample): the counts and partition pruning were as expected.
They were run again on 2026-12-11 with the columns then, and gave the same counts. The grouping by butt log length
instead of species group (2026-12-13) gives the same 6,024 stems for contract 03687424 in the local tests; it has not
been run on the cluster yet.

## Adjusting the preset

```csharp
AzureDataExplorerClientOptions options = new AzureDataExplorerClientOptions().AddHarvesting(harvesting =>
{
    harvesting.TargetSize = 500L * 1024 * 1024;   // bytes of JSON Lines, before compression
});
```

Give the options to the client; `UploadHarvestingAsync` uses them. Everything not adjusted keeps its value.

## Forwarding

Forwarders write what they put at each landing. A document becomes two kinds of telemetries, described in
[Forestry.StanForD.Forwarding's README](../../stanford/Forestry.StanForD.Forwarding/README.md):

- **Partial load**: what was put at one landing from one load, of one delivery.
- **Object end**: the operator marked the object, the site, as finished.

Uploading takes the same one call, with the same client:

```csharp
using FileStream document = File.OpenRead(path);
ClientResult<UploadResult> result = await client.UploadForwardingAsync(document);
```

The date, contract, machine name and sizes follow Harvesting's rules above and below. The rest of the preset is:

| Setting | Value |
|---|---|
| Folder | `partial-load` or `object-end`, then `year=…/month=…/day=…/contract=…` |
| Blob name | `{machine user id}-{document's creation time}-{first load key}.jsonl.gz`, with the object key for object ends |
| Identification | `forestry-ai-forwarding` |

A number the machine did not give is `null`, never 0.

### Leaving out repeated loads

A forwarder sends its earlier loads again in later documents: in the masked samples a load comes about 15 times on
average. One setting chooses which members identify them, and so what counts as a copy:

| Identification | A partial load is its | An object end is its | Manifest per | Fingerprint |
|---|---|---|---|---|
| `forestry-ai-forwarding`, the default | contract number, `MachineUserID`, `LoadKey`, `PartialLoadKey` | contract number, `MachineUserID`, `ObjectKey`, `EndDate` | contract and machine user id | below |
| `stanford-forwarding` | `MachineKey`, `LoadKey`, `PartialLoadKey` | `MachineKey`, `ObjectKey` | machine | none |

`stanford-forwarding` uses only the keys StanForD's documentation names. Choose it for the client:

```csharp
AzureDataExplorerClientOptions options = new AzureDataExplorerClientOptions().AddForwarding(forwarding =>
{
    forwarding.UseIdentification(ForwardingIdentification.StanForD);
});
```

**The fingerprint** is a partial load's `ObjectKey`, `LocationKey`, `DeliveryKey` and `UnloadingTime`. A machine whose
computer was wiped can start its load keys again; a known key with another fingerprint is then stored, and the event
`FingerprintMismatch` is written ([a key used again](../Forestry.ADX/README.md#a-key-used-again)). The keys alone are
not enough, since most loads of a site share all three. In the samples no copy differs in these values, and no two loads
of one contract and machine share them. No sample is known to come from a wiped computer.

**An object ended twice**, because forwarding went on after the first end, has both ends stored by the default, and the
query below gives the one from the latest document.

### Querying loads in ADX

The script [`kusto/Forwarding.kql`](kusto/Forwarding.kql) creates the external tables `PartialLoads` and `ObjectEnds`
over the uploaded blobs, and two functions that give each partial load and object end once, from the latest document:

```kusto
UniquePartialLoads()
| where Contract == "03700739"
| summarize Volume = sum(VolumeUnderBark) by ObjectName, LocationName
```

`UniqueObjectEnds()` answers which sites are finished. Both group by named columns, so the counts do not
depend on the identification. The script was run on a real cluster on 2026-12-22, with the masked documents of the
[samples](../../../samples/stanford/README.md#running-the-upload-sample): the counts were as expected.

### Limits of forwarding

- **A changed unloading time counts twice.** The time belongs to the whole load. If a machine changed it in a later
  document, the load's partial loads would be stored again, and the query would count both. No sample does this.
- **`stanford-forwarding` can lose object ends.** Some machines give every site the same object key. The end of such a
  machine's next site is then taken for a copy and not stored, and nothing says so. The default stores it.
- **Finished does not mean no more loads.** A load can still be unloaded after `EndDate`: in the samples up to 19
  seconds after.
- **Many small blobs.** Nearly every document brings a few new loads, so it makes a blob of its own, and ADX reads many
  small files slowly.
- **Long load keys.** Some machines write 18 digits. The blobs and the script's `long` columns keep them all, but a tool
  reading JSON numbers as floating point rounds them.

## Machine names

A person names the machine, so its name can hold characters a blob name cannot. In the blob's name, letters lose their
marks and other characters become `-`: `Skördare 7/B` becomes `Skordare-7-B`. The uploaded stems and logs keep the real
name.

A contract number is not changed this way: it must be digits ([Contract numbers](#contract-numbers)).

## Contract numbers

Every stem, log, partial load and object end needs an operational contract number made of digits (0-9), or the upload fails with
`InvalidDataException` naming it:

- **Why a contract**: the blobs are partitioned by contract, and the Forestry AI interpretation above counts stems
  within one.
- **Why digits**: StanForD gives the contract number no form or length; it is a string, and optional. This package
  serves the Swedish market, where the operational contract is a number. Digits need no encoding, so the folder's
  `contract=` segment, the `Contract` partition column and each stem's `OperationalContractNumber` are always equal,
  leading zeros included, and a query filtering on one finds the others.

A document from outside that market, with letters or no contract, is read as written by
[Forestry.StanForD.Harvesting](../../stanford/Forestry.StanForD.Harvesting/README.md); only uploading it here fails.

## Later

Quality documents, once a StanForD package of its own reads them, and papiNet's identification for Forwarding.

## Tests

```powershell
dotnet test sdk/azure/Forestry.ADX.StanForD/Forestry.ADX.StanForD.slnx
```

The tests upload the repository's masked samples to a Blob Storage in memory. Every C# example in this README is a test.
