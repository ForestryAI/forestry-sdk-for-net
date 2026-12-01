namespace Forestry.Serialization.Collecting
{
    /// <summary>
    /// One buffer of a <see cref="TelemetryCollectionGroup"/> within one document (spec 006 research R74): its
    /// telemetries in the order they were serialized, what it contains, and its state. A
    /// <see cref="TelemetryCollectionFactory"/> creates it and provides its buffer (memory, file, …)
    /// </summary>
    /// <remarks>
    /// <see cref="Contains{T}"/> and <see cref="CountOf{T}"/> compare the exact type: a collection of only a class
    /// deriving from <c>Stem</c> does not contain <c>Stem</c> (unlike <see cref="Telemetry.Is{T}"/>).
    /// A factory derives from it and implements the protected members over its buffer.
    /// </remarks>
    public abstract class TelemetryCollection
    {
        /// <summary>
        /// A collection of <paramref name="group"/>, opened for writing
        /// </summary>
        /// <param name="group">The group it belongs to</param>
        /// <param name="sequence">1, 2, … within its group in this document</param>
        /// <param name="format">How its bytes are written</param>
        protected TelemetryCollection(TelemetryCollectionGroup group, int sequence, TelemetryCollectionFormat format) =>
            throw new NotImplementedException();

        /// <summary>
        /// The group it belongs to
        /// </summary>
        public TelemetryCollectionGroup Group => throw new NotImplementedException();

        /// <summary>
        /// 1, 2, … within its group in this document
        /// </summary>
        public int Sequence => throw new NotImplementedException();

        /// <summary>
        /// The exact telemetry types written to it, in order of first appearance
        /// </summary>
        public IReadOnlyList<Type> TelemetryTypes => throw new NotImplementedException();

        /// <summary>
        /// Whether a telemetry of exactly <typeparamref name="T"/> was written to it
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <returns></returns>
        public bool Contains<T>() where T : Telemetry => throw new NotImplementedException();

        /// <summary>
        /// Whole telemetries written to it
        /// </summary>
        public long Count => throw new NotImplementedException();

        /// <summary>
        /// Whole telemetries of exactly <typeparamref name="T"/> written to it
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <returns></returns>
        public long CountOf<T>() where T : Telemetry => throw new NotImplementedException();

        /// <summary>
        /// Bytes the format wrote (uncompressed): what its limits count
        /// </summary>
        public long BytesWritten => throw new NotImplementedException();

        /// <summary>
        /// Bytes in its buffer (compressed when the format compresses): what an upload sends; known once sealed
        /// </summary>
        public long Size => throw new NotImplementedException();

        /// <summary>
        /// How its bytes are written
        /// </summary>
        public TelemetryCollectionFormat Format => throw new NotImplementedException();

        /// <summary>
        /// Where it is in its life
        /// </summary>
        public TelemetryCollectionState State => throw new NotImplementedException();

        /// <summary>
        /// When it was sealed (UTC); null while open
        /// </summary>
        public DateTimeOffset? SealedAt => throw new NotImplementedException();

        /// <summary>
        /// A new readable stream over its bytes, from the start; as often as needed (an upload can be retried)
        /// </summary>
        /// <returns></returns>
        /// <exception cref="InvalidOperationException">It is open, or deleted</exception>
        public Stream OpenRead() => throw new NotImplementedException();

        /// <summary>
        /// As <see cref="OpenRead"/>, asynchronously
        /// </summary>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        public ValueTask<Stream> OpenReadAsync(CancellationToken cancellationToken = default) => throw new NotImplementedException();

        /// <summary>
        /// Keep its bytes where its factory keeps kept collections
        /// </summary>
        public void Keep() => throw new NotImplementedException();

        /// <summary>
        /// As <see cref="Keep"/>, asynchronously
        /// </summary>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        public ValueTask KeepAsync(CancellationToken cancellationToken = default) => throw new NotImplementedException();

        /// <summary>
        /// Delete its bytes; reading it afterwards fails
        /// </summary>
        public void Delete() => throw new NotImplementedException();

        /// <summary>
        /// As <see cref="Delete"/>, asynchronously
        /// </summary>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        public ValueTask DeleteAsync(CancellationToken cancellationToken = default) => throw new NotImplementedException();

        /// <summary>
        /// Open its buffer for writing
        /// </summary>
        /// <returns></returns>
        protected abstract Stream OpenWriteCore();

        /// <summary>
        /// Open its buffer for writing, asynchronously
        /// </summary>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected abstract ValueTask<Stream> OpenWriteCoreAsync(CancellationToken cancellationToken);

        /// <summary>
        /// A new readable stream over its buffer
        /// </summary>
        /// <returns></returns>
        protected abstract Stream OpenReadCore();

        /// <summary>
        /// A new readable stream over its buffer, asynchronously
        /// </summary>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected abstract ValueTask<Stream> OpenReadCoreAsync(CancellationToken cancellationToken);

        /// <summary>
        /// The bytes in its buffer
        /// </summary>
        /// <returns></returns>
        protected abstract long GetSizeCore();

        /// <summary>
        /// Keep its buffer where kept collections go
        /// </summary>
        protected abstract void KeepCore();

        /// <summary>
        /// Keep its buffer, asynchronously
        /// </summary>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected abstract ValueTask KeepCoreAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Delete its buffer
        /// </summary>
        protected abstract void DeleteCore();

        /// <summary>
        /// Delete its buffer, asynchronously
        /// </summary>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        protected abstract ValueTask DeleteCoreAsync(CancellationToken cancellationToken);
    }
}
