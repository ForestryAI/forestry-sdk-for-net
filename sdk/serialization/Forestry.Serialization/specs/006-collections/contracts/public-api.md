# Public API: Collections

New and changed public surface of spec 006, as C# signatures without bodies. XML docs on every
member (D0). Decisions: [research.md](../research.md).

## Forestry.Serialization

```csharp
namespace Forestry.Serialization
{
    public abstract partial class Telemetry
    {
        // R68: the enumeration this telemetry came from; null for a telemetry built by hand and not attached
        public TelemetryEnumeration? Enumeration { get; }
    }

    public enum TelemetryEnumerationState { Running, Completed, Abandoned }

    // R68, R69
    public sealed class TelemetryEnumeration : IDisposable, IAsyncDisposable
    {
        public static TelemetryEnumeration Begin();          // for telemetries without a deserialize enumeration

        public TelemetryEnumerationState State { get; }

        public void SetProperty(Type key, object? value);
        public bool TryGetProperty(Type key, out object? value);

        public void Attach(Telemetry telemetry);              // refused when it already has an enumeration

        public void Complete();                               // seals and hands on, synchronously
        public ValueTask CompleteAsync(CancellationToken cancellationToken = default);

        public void Dispose();                                // abandons unless completed
        public ValueTask DisposeAsync();
    }

    public static partial class TelemetrySerialization
    {
        // R70: collections; refused without SerializeOptions.Collecting
        public static void Serialize(Telemetry telemetry, SerializeOptions options);
        public static void Serialize(IEnumerable<Telemetry> telemetries, SerializeOptions options);
        public static ValueTask SerializeAsync(Telemetry telemetry, SerializeOptions options, CancellationToken cancellationToken = default);
        public static Task SerializeAsync(IAsyncEnumerable<Telemetry> telemetries, SerializeOptions options, CancellationToken cancellationToken = default);
    }

    public abstract partial class SerializeOptions
    {
        public CollectingOptions? Collecting { get; set; }   // R71; null: collections off

        // R75
        protected virtual MonitoringCollectionStream CreateCollectionStream(Stream stored, MonitoringCollectionOptions limits);
        protected virtual CollectionFormat CollectionFormat { get; }
        protected virtual bool HasOneSchemaPerOutput { get; }   // false; Parquet later true (FR-001a)
    }
}

namespace Forestry.Serialization.Collecting
{
    // R71
    public sealed class CollectingOptions
    {
        public required CollectionStore Store { get; init; }
        public CollectionHandler Handler { get; init; }                  // default CollectionHandler.Keep
        public Func<Telemetry, string?>? PartitionKey { get; init; }     // null: one partition
        public bool? SeparateTelemetryTypes { get; init; }               // null: the format decides (JSON Lines mixes)
        public MonitoringCollectionOptions? Limits { get; init; }        // null: SerializeOptions.DefaultCollectionOptions
        public bool EndOfSourceSeals { get; init; }                      // default true; false refused
    }

    // R76
    public readonly record struct CollectionKey(string? TelemetryType, string? PartitionKey, Guid Unique);  // type null when mixed

    // R75
    public sealed record CollectionFormat(string MediaType, string Extension, string? ContentEncoding);

    // R73
    public abstract class CollectionStore
    {
        public abstract Stream OpenWrite(CollectionKey key);
        public abstract ValueTask<Stream> OpenWriteAsync(CollectionKey key, CancellationToken cancellationToken);
        public abstract void Seal(CollectionKey key);
        public abstract ValueTask SealAsync(CollectionKey key, CancellationToken cancellationToken);
        public abstract void MarkReady(CollectionKey key);
        public abstract ValueTask MarkReadyAsync(CollectionKey key, CancellationToken cancellationToken);
        public abstract void Keep(CollectionKey key);
        public abstract ValueTask KeepAsync(CollectionKey key, CancellationToken cancellationToken);
        public abstract void Delete(CollectionKey key);
        public abstract ValueTask DeleteAsync(CollectionKey key, CancellationToken cancellationToken);
        public abstract Stream OpenRead(CollectionKey key);
        public abstract ValueTask<Stream> OpenReadAsync(CollectionKey key, CancellationToken cancellationToken);
        public abstract long GetLength(CollectionKey key);

        // startup pass: deletes what was not ready, hands ready collections to the handler
        public void Recover(CollectionHandler handler);
        public ValueTask RecoverAsync(CollectionHandler handler, CancellationToken cancellationToken = default);
    }

    public sealed class MemoryCollectionStore : CollectionStore { /* + Keys by state, for tests */ }
    public sealed class FileCollectionStore : CollectionStore { public FileCollectionStore(string root); }

    // R74
    public abstract class CollectionHandler
    {
        public static CollectionHandler Keep { get; }

        public abstract void Handle(SealedCollection collection);
        public abstract ValueTask HandleAsync(SealedCollection collection, CancellationToken cancellationToken);
    }

    public sealed class SealedCollection : IDisposable, IAsyncDisposable
    {
        public CollectionKey Key { get; }
        public IReadOnlyList<string> TelemetryTypes { get; }   // in order of first appearance
        public string? PartitionKey { get; }
        public CollectionFormat Format { get; }
        public long Size { get; }
        public long TelemetryCount { get; }
        public DateTimeOffset SealedAt { get; }

        public Stream OpenRead();
        public ValueTask<Stream> OpenReadAsync(CancellationToken cancellationToken = default);
        public void Keep();

        public void Dispose();                // deletes unless kept
        public ValueTask DisposeAsync();
    }
}

namespace Forestry.Serialization.Writing
{
    public partial class MonitoringCollectionStream
    {
        protected virtual long PendingBytes { get; }   // R75: 0; counted by IsFull
    }
}
```

## Forestry.Serialization.JsonLines

```csharp
namespace Forestry.Serialization.JsonLines
{
    public enum JsonLinesCompression { None, Gzip }

    public sealed partial class SerializeJsonLinesOptions
    {
        public JsonLinesCompression Compression { get; set; }   // R75; None by default
        // overrides CreateCollectionStream (gzip under the collection stream) and CollectionFormat
    }
}
```

Namespace `Forestry.Serialization.Collecting` and member names are proposals (C5); the namespace of
the JSON Lines package is its existing one.
