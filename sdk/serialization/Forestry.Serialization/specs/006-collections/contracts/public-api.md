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

    // R68: a named, typed key, as HttpRequestOptionsKey<TValue>
    public readonly struct EnumerationPropertyKey<T>
    {
        public EnumerationPropertyKey(string name);
        public string Name { get; }
    }

    // R68, R69
    public sealed class TelemetryEnumeration : IDisposable, IAsyncDisposable
    {
        public static TelemetryEnumeration Begin();          // for telemetries without a deserialize enumeration

        public Guid Id { get; }
        public TelemetryEnumerationState State { get; }

        public void Set<T>(EnumerationPropertyKey<T> key, T value);
        public bool TryGetValue<T>(EnumerationPropertyKey<T> key, [MaybeNullWhen(false)] out T value);

        public void Attach(Telemetry telemetry);              // refused when it already has an enumeration

        public void Complete();                               // hands the document's collections on, synchronously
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

        // R76: the format's collecting
        protected virtual CollectionGrouping DefaultGrouping { get; }       // Any; FromType when HasOneSchemaPerOutput
        protected virtual bool HasOneSchemaPerOutput { get; }               // false
        protected virtual MonitoringCollectionStream CreateCollectionStream(Stream buffer, CollectionGroup group, MonitoringCollectionOptions limits);
        protected virtual CollectionFormat CollectionFormat { get; }
    }
}

namespace Forestry.Serialization.Collecting
{
    // R71
    public sealed class CollectingOptions
    {
        public required CollectionFactory Factory { get; init; }
        public CollectionGrouping? Grouping { get; init; }               // null: the format's default
        public CollectionHandler Handler { get; init; }                  // default CollectionHandler.Keep
        public MonitoringCollectionOptions? Limits { get; init; }        // null: SerializeOptions.DefaultCollectionOptions
        public bool EndOfSourceSeals { get; init; }                      // default true; false refused
    }

    // R72
    public abstract class CollectionGrouping
    {
        public abstract CollectionGroup GroupOf(Telemetry telemetry);

        public static CollectionGrouping Any { get; }        // one group "collection", any type
        public static CollectionGrouping FromType { get; }   // one group per exact type, named after it
    }

    public sealed class CollectionGroup : IEquatable<CollectionGroup>
    {
        public CollectionGroup(string name, IEnumerable<Type>? telemetryTypes = null, IEnumerable<CollectionGroupKey>? keys = null);

        public string Name { get; }
        public IReadOnlyList<Type> TelemetryTypes { get; }   // empty: any
        public IReadOnlyList<CollectionGroupKey> Keys { get; }

        public bool Accepts<T>() where T : Telemetry;        // exact type
        public bool Accepts(Type telemetryType);
    }

    public sealed record CollectionGroupKey(string Member, string? Form, string Value);

    // R76
    public sealed record CollectionFormat(string MediaType, string Extension, string? ContentEncoding);

    public enum CollectionState { Open, Sealed, Ready, Kept, Deleted }

    // R74
    public abstract class Collection
    {
        public CollectionGroup Group { get; }
        public int Sequence { get; }
        public IReadOnlyList<Type> TelemetryTypes { get; }  // exact types written, first appearance order
        public bool Contains<T>() where T : Telemetry;      // exact type
        public long Count { get; }
        public long CountOf<T>() where T : Telemetry;
        public long BytesWritten { get; }
        public long Size { get; }
        public CollectionFormat Format { get; }
        public CollectionState State { get; }
        public DateTimeOffset? SealedAt { get; }

        public Stream OpenRead();
        public ValueTask<Stream> OpenReadAsync(CancellationToken cancellationToken = default);
        public void Keep();
        public ValueTask KeepAsync(CancellationToken cancellationToken = default);
        public void Delete();
        public ValueTask DeleteAsync(CancellationToken cancellationToken = default);

        // for factories
        protected Collection(CollectionGroup group, int sequence, CollectionFormat format);
        protected abstract Stream OpenWriteCore();
        protected abstract ValueTask<Stream> OpenWriteCoreAsync(CancellationToken cancellationToken);
        protected abstract Stream OpenReadCore();
        protected abstract ValueTask<Stream> OpenReadCoreAsync(CancellationToken cancellationToken);
        protected abstract long GetSizeCore();
        protected abstract void KeepCore();
        protected abstract ValueTask KeepCoreAsync(CancellationToken cancellationToken);
        protected abstract void DeleteCore();
        protected abstract ValueTask DeleteCoreAsync(CancellationToken cancellationToken);
    }

    // R73
    public sealed class Collections : IReadOnlyCollection<Collection>
    {
        public Guid EnumerationId { get; }
        public IReadOnlyList<CollectionGroup> Groups { get; }
        public IReadOnlyList<Collection> InGroup(CollectionGroup group);
        public int Count { get; }                            // collections
        public long TelemetryCount { get; }
        public long Size { get; }
        public void KeepAll();
        public ValueTask KeepAllAsync(CancellationToken cancellationToken = default);
        public void DeleteAll();
        public ValueTask DeleteAllAsync(CancellationToken cancellationToken = default);
    }

    // R74
    public abstract class CollectionFactory
    {
        public abstract Collection Create(TelemetryEnumeration enumeration, CollectionGroup group, int sequence, CollectionFormat format);
        public abstract ValueTask<Collection> CreateAsync(TelemetryEnumeration enumeration, CollectionGroup group, int sequence, CollectionFormat format, CancellationToken cancellationToken);
        public abstract void MarkReady(Collections collections);
        public abstract ValueTask MarkReadyAsync(Collections collections, CancellationToken cancellationToken);
        public abstract void Recover(CollectionHandler handler);
        public abstract ValueTask RecoverAsync(CollectionHandler handler, CancellationToken cancellationToken = default);
    }

    public sealed class MemoryCollectionFactory : CollectionFactory { }
    public sealed class FileCollectionFactory : CollectionFactory { public FileCollectionFactory(string root); }

    // R75
    public abstract class CollectionHandler
    {
        public static CollectionHandler Keep { get; }

        public abstract void Handle(Collections collections);
        public abstract ValueTask HandleAsync(Collections collections, CancellationToken cancellationToken);
    }
}

namespace Forestry.Serialization.Writing
{
    public partial class MonitoringCollectionStream
    {
        protected virtual long PendingBytes { get; }   // R76: 0; counted by IsFull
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
        public JsonLinesCompression Compression { get; set; }   // R76; None by default
        // overrides CreateCollectionStream (gzip under the collection stream) and CollectionFormat
    }
}
```

Namespace `Forestry.Serialization.Collecting` and member names are proposals (C5). `Collections` as a
type name next to `System.Collections` may read oddly in `using` lists; an alternative is
`CollectionSet` (T001).
