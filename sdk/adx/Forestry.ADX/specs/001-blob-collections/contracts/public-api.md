# Contract: public API after spec 001

Shapes, not code; XML docs on every member.

## Forestry.ADX (namespace `Forestry.ADX`)

```csharp
public class AzureDataExplorerClient
{
    protected AzureDataExplorerClient();                       // for mocking
    public AzureDataExplorerClient(
        Uri container,
        AuthenticationTokenProvider credential,
        AzureDataExplorerClientOptions? options = null);

    public Uri Container { get; }
    public AzureDataExplorerClientOptions Options { get; }     // holds the named upload options

    public virtual Task<ClientResult<UploadResult>> UploadAsync(
        Stream document, UploadOptions options, CancellationToken cancellationToken = default);
    public virtual Task<ClientResult<UploadResult>> UploadAsync(
        PipeReader document, UploadOptions options, CancellationToken cancellationToken = default);
}

public class AzureDataExplorerClientOptions : ClientPipelineOptions
{
    public IDictionary<string, UploadOptions> Uploads { get; }
}

public sealed class UploadOptions
{
    public UploadOptions(Func<DeserializeOptions> createDeserializeOptions, SerializeJsonLinesOptions serialize);
    public Func<DeserializeOptions> CreateDeserializeOptions { get; set; }   // again only when uploads overlap
    public SerializeJsonLinesOptions SerializeOptions { get; }
    public Func<BlobDefinition> CreateBlobDefinition { get; set; }   // called once per upload
    public long BlockSize { get; set; }   // 4 MiB
    public long TargetSize { get; set; }  // 100 MiB
}

public abstract class BlobDefinition
{
    public abstract BlobPartition? GetPartition(Telemetry telemetry);   // null: left out
}

public abstract class BlobPartition
{
    public abstract string Path { get; }                   // read once per partition
    public abstract string GetBlobName(Telemetry first);   // once per collection
    public abstract long GetSequence(Telemetry telemetry); // every telemetry
}

public sealed class UploadResult
{
    public IReadOnlyList<UploadedBlob> Blobs { get; }
    public IReadOnlyDictionary<Type, long> LeftOut { get; }
}

public sealed class UploadedBlob
{
    public string Name { get; }
    public Type TelemetryType { get; }
    public long? First { get; }
    public long? Last { get; }
    public long Count { get; }
    public UploadResponseType ResponseType { get; }
    public int? Status { get; }          // NotCommitted only
    public string? ErrorCode { get; }    // NotCommitted only
}

public enum UploadResponseType { Committed, AlreadyUploaded, NotCommitted }
```

## Forestry.ADX.StanForD (namespace `Forestry.ADX.StanForD`)

```csharp
public static class HarvestingUpload
{
    public const string Name = "Harvesting";

    public static UploadOptions CreateOptions();     // CreateBlobDefinition = () => new HarvestingBlobDefinition()

    public static AzureDataExplorerClientOptions AddHarvesting(
        this AzureDataExplorerClientOptions options, Action<UploadOptions>? configure = null);

    public static Task<ClientResult<UploadResult>> UploadHarvestingAsync(
        this AzureDataExplorerClient client, Stream document, CancellationToken cancellationToken = default);
    public static Task<ClientResult<UploadResult>> UploadHarvestingAsync(
        this AzureDataExplorerClient client, PipeReader document, CancellationToken cancellationToken = default);
}
```

public sealed class HarvestingBlobDefinition : BlobDefinition { /* R9 */ }

## Blob Storage calls (REST, `x-ms-version: 2025-01-05`)

| Call | Request | Success | Other |
|---|---|---|---|
| Put Block | `PUT {container}/{blob}?comp=block&blockid={base64}`, body: one gzip member | 201 | retried per Forestry.Core; then the upload throws |
| Put Block List | `PUT {container}/{blob}?comp=blocklist`, `If-None-Match: *`, `x-ms-blob-content-type: application/x-ndjson`, `x-ms-meta-first/last/count`, body: `<BlockList><Latest>…</Latest></BlockList>` | 201 → Committed | 409 `BlobAlreadyExists` or 412 → AlreadyUploaded; other after retries → NotCommitted |
