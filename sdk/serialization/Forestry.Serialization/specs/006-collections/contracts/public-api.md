# Public API: Observing a deserialization

New public surface of spec 006, as C# signatures without bodies. XML docs on every member (D0). Decisions:
[research.md](../research.md).

```csharp
namespace Forestry.Serialization.Observing
{
    // R68: the asynchronous pair, in the shape of Orleans' streams; the synchronous pair is the BCL's
    // IObserver<T> and IObservable<T>
    public interface IAsyncObserver<in T>
    {
        ValueTask OnNextAsync(T value, CancellationToken cancellationToken);
        ValueTask OnCompletedAsync(CancellationToken cancellationToken);
        ValueTask OnErrorAsync(Exception error, CancellationToken cancellationToken);
    }

    public interface IAsyncObservable<out T>
    {
        ValueTask<IAsyncDisposable> SubscribeAsync(IAsyncObserver<T> observer, CancellationToken cancellationToken);
    }

    // R69: a subscription point's list, locked with the options
    public sealed class SubscriptionCollection<TSubscription> : IReadOnlyList<TSubscription>
    {
        public void Add(TSubscription subscription);
        public bool Remove(TSubscription subscription);
        public void Clear();
        public int Count { get; }
        public TSubscription this[int index] { get; }
        public IEnumerator<TSubscription> GetEnumerator();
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
        // R69: subscription factories, asked once per deserialization, in order
        public SubscriptionCollection<Action<IObservable<Telemetry>>> Subscriptions { get; }
        public SubscriptionCollection<Func<IAsyncObservable<Telemetry>, CancellationToken, ValueTask>> AsyncSubscriptions { get; }
    }
}
```

Internal (R70): `ObservedTelemetryEnumerator`, `ObservedTelemetryAsyncEnumerator`, implementing
`IObservable<Telemetry>` (both) and `IAsyncObservable<Telemetry>` (the asynchronous one).

Names and the namespace `Forestry.Serialization.Observing` are proposals (C5, T001).
