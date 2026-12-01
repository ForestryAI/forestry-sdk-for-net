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
        protected virtual TelemetryCollectionGrouping DefaultGrouping { get; }       // Any; FromType when RequiresSingleTelemetryType
        protected virtual bool RequiresSingleTelemetryType { get; }         // false; Parquet later true (one schema per output)
        protected virtual TelemetryCollectionStream CreateCollectionStream(Stream buffer, TelemetryCollectionGroup group, TelemetryCollectionLimits limits);
        protected virtual TelemetryCollectionFormat CollectionFormat { get; }
    }
}

namespace Forestry.Serialization.Collecting
{
    // R71
    public sealed class CollectingOptions
    {
        public required TelemetryCollectionFactory Factory { get; init; }
        public TelemetryCollectionGrouping? Grouping { get; init; }               // null: the format's default
        public TelemetryCollectionHandler? Handler { get; init; }                 // null: TelemetryCollectionHandler.Keep
        public TelemetryCollectionLimits? Limits { get; init; }        // null: SerializeOptions.DefaultCollectionLimits
        public bool EndOfSourceSeals { get; init; }                      // default true; false refused
    }

    // R72
    public abstract class TelemetryCollectionGrouping
    {
        public abstract TelemetryCollectionGroup GroupOf(Telemetry telemetry);

        public static TelemetryCollectionGrouping Any { get; }        // one group "collection", any type
        public static TelemetryCollectionGrouping FromType { get; }   // one group per exact type, named after it
    }

    public sealed class TelemetryCollectionGroup : IEquatable<TelemetryCollectionGroup>
    {
        public TelemetryCollectionGroup(string name, IEnumerable<Type>? telemetryTypes = null, IEnumerable<TelemetryCollectionGroupHole>? holes = null);

        public string Name { get; }
        public IReadOnlyList<Type> TelemetryTypes { get; }   // empty: any
        public IReadOnlyList<TelemetryCollectionGroupHole> Holes { get; }

        public bool Accepts<T>() where T : Telemetry;        // exact type
        public bool Accepts(Type telemetryType);
    }

    public sealed record TelemetryCollectionGroupHole(string? Format, string Text, Type ValueType);

    // R72: a key declared once per telemetry type, with an interpolated string; groups cached by text
    public delegate void TelemetryCollectionGroupKeyFormatter<TTelemetry>(TTelemetry telemetry, TelemetryCollectionGroupKeyWriter key)
        where TTelemetry : Telemetry;

    public sealed class TelemetryCollectionGroupKey<TTelemetry> where TTelemetry : Telemetry
    {
        public TelemetryCollectionGroupKey(TelemetryCollectionGroupKeyFormatter<TTelemetry> formatter);
        public TelemetryCollectionGroup GroupOf(TTelemetry telemetry);   // cached by the written text
    }

    public sealed class TelemetryCollectionGroupKeyWriter           // one per thread, created by the key
    {
        public void Write([InterpolatedStringHandlerArgument("")] ref TelemetryCollectionGroupKeyHandler text);
    }

    [InterpolatedStringHandler]
    public ref struct TelemetryCollectionGroupKeyHandler
    {
        public TelemetryCollectionGroupKeyHandler(int literalLength, int formattedCount, TelemetryCollectionGroupKeyWriter key);
        public void AppendLiteral(string value);
        public void AppendFormatted<T>(T value, string? format = null);  // ISpanFormattable, invariant culture
        public void AppendFormatted(ReadOnlySpan<char> value);
        public void AppendFormatted(string? value);
    }

    // R76
    public sealed record TelemetryCollectionFormat(string ContentType, string Extension, string? ContentEncoding);

    public enum TelemetryCollectionState { Open, Sealed, Ready, Kept, Deleted }

    // R74
    public abstract class TelemetryCollection
    {
        public TelemetryCollectionGroup Group { get; }
        public int Sequence { get; }
        public IReadOnlyList<Type> TelemetryTypes { get; }  // exact types written, first appearance order
        public bool Contains<T>() where T : Telemetry;      // exact type
        public long Count { get; }
        public long CountOf<T>() where T : Telemetry;
        public long BytesWritten { get; }
        public long Size { get; }
        public TelemetryCollectionFormat Format { get; }
        public TelemetryCollectionState State { get; }
        public DateTimeOffset? SealedAt { get; }

        public Stream OpenRead();
        public ValueTask<Stream> OpenReadAsync(CancellationToken cancellationToken = default);
        public void Keep();
        public ValueTask KeepAsync(CancellationToken cancellationToken = default);
        public void Delete();
        public ValueTask DeleteAsync(CancellationToken cancellationToken = default);

        // for factories
        protected TelemetryCollection(TelemetryCollectionGroup group, int sequence, TelemetryCollectionFormat format);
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
    public sealed class TelemetryCollectionSet : IReadOnlyCollection<TelemetryCollection>
    {
        public Guid EnumerationId { get; }
        public IReadOnlyList<TelemetryCollectionGroup> Groups { get; }
        public IReadOnlyList<TelemetryCollection> InGroup(TelemetryCollectionGroup group);
        public int Count { get; }                            // collections
        public long TelemetryCount { get; }
        public long Size { get; }
        public void KeepAll();
        public ValueTask KeepAllAsync(CancellationToken cancellationToken = default);
        public void DeleteAll();
        public ValueTask DeleteAllAsync(CancellationToken cancellationToken = default);
    }

    // R74
    public abstract class TelemetryCollectionFactory
    {
        public abstract TelemetryCollection Create(TelemetryEnumeration enumeration, TelemetryCollectionGroup group, int sequence, TelemetryCollectionFormat format);
        public abstract ValueTask<TelemetryCollection> CreateAsync(TelemetryEnumeration enumeration, TelemetryCollectionGroup group, int sequence, TelemetryCollectionFormat format, CancellationToken cancellationToken);
        public abstract void MarkReady(TelemetryCollectionSet collections);
        public abstract ValueTask MarkReadyAsync(TelemetryCollectionSet collections, CancellationToken cancellationToken);
        public abstract void Recover(TelemetryCollectionHandler handler);
        public abstract ValueTask RecoverAsync(TelemetryCollectionHandler handler, CancellationToken cancellationToken = default);
    }

    public sealed class MemoryTelemetryCollectionFactory : TelemetryCollectionFactory { public int BufferCount { get; } }   // buffers not deleted, for tests
    public sealed class FileTelemetryCollectionFactory : TelemetryCollectionFactory { public FileTelemetryCollectionFactory(string root); public string Root { get; } }

    // R75
    public abstract class TelemetryCollectionHandler
    {
        public static TelemetryCollectionHandler Keep { get; }

        public abstract void Handle(TelemetryCollectionSet collections);
        public abstract ValueTask HandleAsync(TelemetryCollectionSet collections, CancellationToken cancellationToken);
    }
}

namespace Forestry.Serialization.Writing
{
    // R83: spec 004's writers renamed (MonitoringCollectionStream, MonitoringCollectionPipeWriter,
    // MonitoringCollectionOptions); members unchanged
    public partial class TelemetryCollectionStream
    {
        protected virtual long PendingBytes { get; }   // R76: 0; counted by IsFull
    }
    public partial class TelemetryCollectionPipeWriter { }
    public sealed partial class TelemetryCollectionLimits { }
}

namespace Forestry.Serialization
{
    public abstract partial class SerializeOptions
    {
        public TelemetryCollectionLimits DefaultCollectionLimits { get; set; }   // R83: was DefaultCollectionOptions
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
        // overrides CreateCollectionStream (gzip under the collection stream) and TelemetryCollectionFormat
    }
}
```

Namespace `Forestry.Serialization.Collecting` and member names are proposals (C5). `TelemetryCollectionSet` as a
type name next to `System.Collections` may read oddly in `using` lists; an alternative is
`CollectionSet` (T001).
