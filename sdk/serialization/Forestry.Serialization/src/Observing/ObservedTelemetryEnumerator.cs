namespace Forestry.Serialization.Observing
{
    /// <summary>
    /// A synchronous deserialization made observable (spec 006 research R70, R71): as
    /// <see cref="ObservedTelemetryAsyncEnumerator"/>, with the synchronous observers of
    /// <see cref="DeserializeOptions.Observers"/> only. It refuses to start while
    /// <see cref="DeserializeOptions.AsyncObservers"/> is not empty, since it cannot await them (FR-006)
    /// </summary>
    /// <param name="telemetries">The format's enumerator</param>
    /// <param name="options">The deserialization's options, holding the factories</param>
    internal sealed class ObservedTelemetryEnumerator(
        IEnumerator<Telemetry> telemetries,
        DeserializeOptions options) : IEnumerator<Telemetry>
    {
        private readonly List<IObserver<Telemetry>> _observers = [];

        private bool _isStarted;

        private bool _isEnded;

        /// <inheritdoc/>
        public Telemetry Current => telemetries.Current;

        object System.Collections.IEnumerator.Current => Current;

        /// <summary>
        /// Read the next telemetry and tell it to every observer before handing it out; at the end, tell completion
        /// before reporting it. A failure is told to every observer, then rethrown
        /// </summary>
        /// <returns></returns>
        /// <exception cref="InvalidOperationException">Asynchronous observer factories were added: they need
        /// <c>DeserializeAsync</c></exception>
        public bool MoveNext()
        {
            if (_isEnded)
            {
                return false;
            }

            if (!_isStarted)
            {
                _isStarted = true;

                if (options.HasAsyncObserverFactories)
                {
                    _isEnded = true;
                    Throwing.WhenAsyncObserversOnSynchronousPath();
                }

                try
                {
                    CreateObservers();
                }
                catch (Exception exception)
                {
                    Fail(exception);
                    throw;
                }
            }

            bool moved;

            try
            {
                moved = telemetries.MoveNext();
            }
            catch (Exception exception)
            {
                Fail(exception);
                throw;
            }

            if (moved)
            {
                Telemetry telemetry = telemetries.Current;

                try
                {
                    foreach (IObserver<Telemetry> observer in _observers)
                    {
                        observer.OnNext(telemetry);
                    }
                }
                catch (Exception exception)
                {
                    // an observer failed: reading stops, every observer hears it (research R71)
                    Fail(exception);
                    throw;
                }

                return true;
            }

            Complete();
            return false;
        }

        /// <summary>
        /// Not supported: a deserialization is read once
        /// </summary>
        public void Reset() => throw new NotSupportedException();

        /// <summary>
        /// Tell every observer an <see cref="EnumerationStoppedException"/> when the enumeration has not ended (the
        /// consumer stopped early), then dispose the format's enumerator
        /// </summary>
        public void Dispose()
        {
            try
            {
                if (_isStarted && !_isEnded)
                {
                    Fail(new EnumerationStoppedException());
                }
            }
            finally
            {
                telemetries.Dispose();
            }
        }

        /// <summary>
        /// Call every factory once, in list order; null skips
        /// </summary>
        private void CreateObservers()
        {
            foreach (Func<IObserver<Telemetry>?> factory in options.Observers)
            {
                if (factory() is { } observer)
                {
                    _observers.Add(observer);
                }
            }
        }

        /// <summary>
        /// The source was read completely: tell every observer, even when one fails; then rethrow the failures
        /// </summary>
        private void Complete()
        {
            _isEnded = true;
            List<Exception>? failures = null;

            foreach (IObserver<Telemetry> observer in _observers)
            {
                try
                {
                    observer.OnCompleted();
                }
                catch (Exception exception)
                {
                    (failures ??= []).Add(exception);
                }
            }

            ObservingFailures.ThrowWhenAny(failures);
        }

        /// <summary>
        /// The enumeration ended without completing: tell every observer <paramref name="error"/>, once, even when
        /// one fails; when observers fail here, throw <paramref name="error"/> and their failures together
        /// </summary>
        /// <param name="error"></param>
        private void Fail(Exception error)
        {
            _isEnded = true;
            List<Exception>? failures = null;

            foreach (IObserver<Telemetry> observer in _observers)
            {
                try
                {
                    observer.OnError(error);
                }
                catch (Exception exception)
                {
                    (failures ??= []).Add(exception);
                }
            }

            if (failures is not null)
            {
                throw new AggregateException([error, .. failures]);
            }
        }
    }
}
