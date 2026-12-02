namespace Forestry.Serialization.Observing
{
    /// <summary>
    /// An asynchronous deserialization made observable (spec 006 research R70): wraps the enumerator an entry point
    /// would return, only when the options have observer factories. At the first move it calls every factory once,
    /// asynchronous ones first, then synchronous ones, each in list order (null skipped); then it tells every observer
    /// each telemetry before handing it out, and completion before reporting the end. It waits for each call before
    /// reading on
    /// </summary>
    /// <param name="telemetries">The enumerator the entry point would return (the format's, or its owning wrapper)</param>
    /// <param name="options">The deserialization's options, holding the factories</param>
    /// <param name="cancellationToken">The enumeration's token, passed to asynchronous observers</param>
    internal sealed class ObservedTelemetryAsyncEnumerator(
        IAsyncEnumerator<Telemetry> telemetries,
        DeserializeOptions options,
        CancellationToken cancellationToken) : IAsyncEnumerator<Telemetry>
    {
        private readonly List<IAsyncObserver<Telemetry>> _asyncObservers = [];

        private readonly List<IObserver<Telemetry>> _observers = [];

        private bool _isStarted;

        private bool _isEnded;

        /// <inheritdoc/>
        public Telemetry Current => telemetries.Current;

        /// <summary>
        /// Read the next telemetry and tell it to every observer before handing it out; at the end, tell completion
        /// before reporting it
        /// </summary>
        /// <returns></returns>
        public async ValueTask<bool> MoveNextAsync()
        {
            if (!_isStarted)
            {
                _isStarted = true;
                CreateObservers();
            }

            if (_isEnded)
            {
                return false;
            }

            if (await telemetries.MoveNextAsync().ConfigureAwait(false))
            {
                Telemetry telemetry = telemetries.Current;

                foreach (IAsyncObserver<Telemetry> observer in _asyncObservers)
                {
                    await observer.OnNextAsync(telemetry, cancellationToken).ConfigureAwait(false);
                }

                foreach (IObserver<Telemetry> observer in _observers)
                {
                    observer.OnNext(telemetry);
                }

                return true;
            }

            _isEnded = true;

            foreach (IAsyncObserver<Telemetry> observer in _asyncObservers)
            {
                await observer.OnCompletedAsync(cancellationToken).ConfigureAwait(false);
            }

            foreach (IObserver<Telemetry> observer in _observers)
            {
                observer.OnCompleted();
            }

            return false;
        }

        /// <summary>
        /// Dispose the wrapped enumerator
        /// </summary>
        /// <returns></returns>
        public ValueTask DisposeAsync() => telemetries.DisposeAsync();

        /// <summary>
        /// Call every factory once, asynchronous ones first, each in list order; null skips
        /// </summary>
        private void CreateObservers()
        {
            foreach (Func<IAsyncObserver<Telemetry>?> factory in options.AsyncObservers)
            {
                if (factory() is { } observer)
                {
                    _asyncObservers.Add(observer);
                }
            }

            foreach (Func<IObserver<Telemetry>?> factory in options.Observers)
            {
                if (factory() is { } observer)
                {
                    _observers.Add(observer);
                }
            }
        }
    }
}
