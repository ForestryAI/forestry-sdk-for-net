# Contract: public API and script

Additions only; nothing released changes.

```csharp
namespace Forestry.ADX.StanForD
{
    public static class ForwardingUpload
    {
        public const string Name = "Forwarding";

        public static UploadOptions CreateOptions();

        public static AzureDataExplorerClientOptions AddForwarding(
            this AzureDataExplorerClientOptions options, Action<UploadOptions>? configure = null);

        public static UploadOptions UseIdentification(this UploadOptions options, ForwardingIdentification identification);

        public static Task<ClientResult<UploadResult>> UploadForwardingAsync(
            this AzureDataExplorerClient client, Stream document, CancellationToken cancellationToken = default);

        public static Task<ClientResult<UploadResult>> UploadForwardingAsync(
            this AzureDataExplorerClient client, PipeReader document, CancellationToken cancellationToken = default);
    }

    public sealed class ForwardingBlobDefinition : BlobDefinition
    {
        public override BlobPartition? GetPartition(Telemetry telemetry);
    }

    public sealed class ForwardingIdentification
    {
        public static ForwardingIdentification ForestryAI { get; }   // forestry-ai-forwarding, the default
        public static ForwardingIdentification StanForD { get; }     // stanford-forwarding

        public string Name { get; }
        public Forestry.StanForD.Forwarding.MetricIdentification MetricIdentification { get; }
        public TelemetryIdentification CreateIdentification();
    }
}
```

## Use

```csharp
using FileStream document = File.OpenRead(path);
ClientResult<UploadResult> result = await client.UploadForwardingAsync(document);
```

## Errors

| When | What |
|---|---|
| The contract is empty or not digits | `InvalidDataException` naming the load or object end; nothing stored |
| A value the identification needs is missing | `InvalidDataException`, unless `InvalidIdentity` says otherwise |
| The client, options, document or identification is null | `ArgumentNullException` |

## `kusto/Forwarding.kql`

```kusto
.create-or-alter external table PartialLoads ( ... )   // partial-load/, partition by (Day:datetime, Contract:string)
.create-or-alter external table ObjectEnds ( ... )     // object-end/, the same partitions

UniquePartialLoads()
    external_table("PartialLoads")
    | summarize arg_max(ForwardingCreationTime, *) by Contract, MachineUserID, LoadKey, PartialLoadKey, ObjectKey, LocationKey, DeliveryKey, UnloadingTime

UniqueObjectEnds()
    external_table("ObjectEnds")
    | summarize arg_max(ForwardingCreationTime, *) by Contract, MachineUserID, ObjectKey
```
