using Forestry.Serialization;
using Forestry.Serialization.Observing;

namespace Forestry.ADX.Tests.Fixtures
{
    /// <summary>
    /// A caller's own observer of a deserialization, calling back for each telemetry
    /// </summary>
    public sealed class CallbackObserver(Action<Telemetry> onNext) : IAsyncObserver<Telemetry>
    {
        public ValueTask OnNextAsync(Telemetry value, CancellationToken cancellationToken)
        {
            onNext(value);
            return ValueTask.CompletedTask;
        }

        public ValueTask OnCompletedAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask OnErrorAsync(Exception error, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
