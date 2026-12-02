using System.Runtime.ExceptionServices;

namespace Forestry.Serialization.Observing
{
    /// <summary>
    /// An asynchronous deserialization made observable (spec 006 research R70, R71): wraps the enumerator an entry
    /// point would return, only when the options have observer factories. At the first move it calls every factory
    /// once, asynchronous ones first, then synchronous ones, each in list order (null skipped); then it tells every
    /// observer each telemetry before handing it out, and completion before reporting the end, waiting for each call.
    /// Any other end is told once to every observer as an error: reading's exception, a cancellation, an observer's
    /// failure (reading then stops), or an <see cref="EnumerationStoppedException"/> when disposed before the end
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
        /// before reporting it. A failure is told to every observer, then rethrown
        /// </summary>
        /// <returns></returns>
        public async ValueTask<bool> MoveNextAsync()
        {
            if (_isEnded)
            {
                return false;
            }

            if (!_isStarted)
            {
                _isStarted = true;

                try
                {
                    CreateObservers();
                }
                catch (Exception exception)
                {
                    await FailAsync(exception).ConfigureAwait(false);
                    throw;
                }
            }

            bool moved;

            try
            {
                moved = await telemetries.MoveNextAsync().ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                await FailAsync(exception).ConfigureAwait(false);
                throw;
            }

            if (moved)
            {
                Telemetry telemetry = telemetries.Current;

                try
                {
                    foreach (IAsyncObserver<Telemetry> observer in _asyncObservers)
                    {
                        await observer.OnNextAsync(telemetry, cancellationToken).ConfigureAwait(false);
                    }

                    foreach (IObserver<Telemetry> observer in _observers)
                    {
                        observer.OnNext(telemetry);
                    }
                }
                catch (Exception exception)
                {
                    // an observer failed: reading stops, every observer hears it (research R71, developer Q2)
                    await FailAsync(exception).ConfigureAwait(false);
                    throw;
                }

                return true;
            }

            await CompleteAsync().ConfigureAwait(false);
            return false;
        }

        /// <summary>
        /// Tell every observer an <see cref="EnumerationStoppedException"/> when the enumeration has not ended (the
        /// consumer stopped early), then dispose the wrapped enumerator
        /// </summary>
        /// <returns></returns>
        public async ValueTask DisposeAsync()
        {
            try
            {
                if (_isStarted && !_isEnded)
                {
                    await FailAsync(new EnumerationStoppedException()).ConfigureAwait(false);
                }
            }
            finally
            {
                await telemetries.DisposeAsync().ConfigureAwait(false);
            }
        }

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

        /// <summary>
        /// The source was read completely: tell every observer, even when one fails; then rethrow the failures
        /// </summary>
        /// <returns></returns>
        private async ValueTask CompleteAsync()
        {
            _isEnded = true;
            List<Exception>? failures = null;

            foreach (IAsyncObserver<Telemetry> observer in _asyncObservers)
            {
                try
                {
                    await observer.OnCompletedAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (Exception exception)
                {
                    (failures ??= []).Add(exception);
                }
            }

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
        /// one fails. When observers fail here, throw <paramref name="error"/> and their failures together; otherwise
        /// return, so the caller rethrows <paramref name="error"/> as it is
        /// </summary>
        /// <param name="error"></param>
        /// <returns></returns>
        private async ValueTask FailAsync(Exception error)
        {
            _isEnded = true;
            List<Exception>? failures = null;

            foreach (IAsyncObserver<Telemetry> observer in _asyncObservers)
            {
                try
                {
                    await observer.OnErrorAsync(error, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception exception)
                {
                    (failures ??= []).Add(exception);
                }
            }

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

    /// <summary>
    /// Rethrowing observers' failures at the end of an observed deserialization (research R71)
    /// </summary>
    internal static class ObservingFailures
    {
        /// <summary>
        /// None: nothing; one: rethrown as it is; several: together in an <see cref="AggregateException"/>
        /// </summary>
        /// <param name="failures"></param>
        public static void ThrowWhenAny(List<Exception>? failures)
        {
            switch (failures)
            {
                case null or []:
                    return;
                case [Exception single]:
                    ExceptionDispatchInfo.Capture(single).Throw();
                    return;
                default:
                    throw new AggregateException(failures);
            }
        }
    }
}
