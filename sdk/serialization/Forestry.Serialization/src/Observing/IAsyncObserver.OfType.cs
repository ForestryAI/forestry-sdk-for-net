namespace Forestry.Serialization.Observing
{
    /// <summary>
    /// An observer that can be awaited (spec 006 research R68): the asynchronous counterpart of the BCL's
    /// <see cref="IObserver{T}"/>, in the shape of Microsoft Orleans' stream observer, without referencing it.
    /// Returned by a factory in <see cref="DeserializeOptions.AsyncObservers"/>, it hears one deserialization: each
    /// telemetry before it is handed out, then completion or an error, once
    /// </summary>
    /// <typeparam name="T">What is observed: <see cref="Telemetry"/> for a deserialization</typeparam>
    /// <remarks>
    /// The deserialization waits for each call before reading on; anything more (buffering, parallel writes) is the
    /// observer's own.
    /// </remarks>
    public interface IAsyncObserver<in T>
    {
        /// <summary>
        /// The next value: for a deserialization, the telemetry about to be handed out
        /// </summary>
        /// <param name="value"></param>
        /// <param name="cancellationToken">The enumeration's token</param>
        /// <returns></returns>
        ValueTask OnNextAsync(T value, CancellationToken cancellationToken);

        /// <summary>
        /// The source was read completely; no value follows
        /// </summary>
        /// <param name="cancellationToken">The enumeration's token</param>
        /// <returns></returns>
        ValueTask OnCompletedAsync(CancellationToken cancellationToken);

        /// <summary>
        /// The enumeration ended without completing: <paramref name="error"/> says why (reading's exception, an
        /// <see cref="OperationCanceledException"/> for a cancellation, an <see cref="EnumerationStoppedException"/>
        /// when the consumer stopped early, or an observer's exception); no value follows
        /// </summary>
        /// <param name="error"></param>
        /// <param name="cancellationToken">The enumeration's token</param>
        /// <returns></returns>
        ValueTask OnErrorAsync(Exception error, CancellationToken cancellationToken);
    }
}
