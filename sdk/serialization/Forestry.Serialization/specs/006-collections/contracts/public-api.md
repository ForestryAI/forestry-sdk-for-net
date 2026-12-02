# Public API: Observing a deserialization

New public surface of spec 006, as C# signatures without bodies. XML docs on every member (D0). Decisions:
[research.md](../research.md).

```csharp
namespace Forestry.Serialization.Observing
{
    // R68: the asynchronous observer, in the shape of Orleans' IAsyncObserver<T>; the synchronous one is the
    // BCL's IObserver<T>
    public interface IAsyncObserver<in T>
    {
        ValueTask OnNextAsync(T value, CancellationToken cancellationToken);
        ValueTask OnCompletedAsync(CancellationToken cancellationToken);
        ValueTask OnErrorAsync(Exception error, CancellationToken cancellationToken);
    }

    // R71: the consumer stopped before the source's end
    public sealed class EnumerationStoppedException : OperationCanceledException
    {
        public EnumerationStoppedException();
        public EnumerationStoppedException(string? message);
        public EnumerationStoppedException(string? message, Exception? innerException);
    }
}

namespace Forestry.Serialization
{
    public abstract partial class DeserializeOptions
    {
        // R69: observer factories, called once per deserialization, in list order; null skips it.
        // Plain lists, locked with the options like Converters
        public IList<Func<IObserver<Telemetry>?>> Observers { get; }
        public IList<Func<IAsyncObserver<Telemetry>?>> AsyncObservers { get; }
    }
}
```

Internal (R70): `ObservedTelemetryEnumerator`, `ObservedTelemetryAsyncEnumerator`.

Names and the namespace `Forestry.Serialization.Observing` are proposals (C5, T001).
