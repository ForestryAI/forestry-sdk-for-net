namespace Forestry.Serialization.Collecting
{
    /// <summary>
    /// Collections in memory (spec 006 research R74): fast, for tests and small documents; lost on a crash, so
    /// <see cref="Recover"/> finds nothing
    /// </summary>
    public sealed class MemoryTelemetryCollectionFactory : TelemetryCollectionFactory
    {
        /// <summary>
        /// A factory of collections in memory
        /// </summary>
        public MemoryTelemetryCollectionFactory()
        {
        }

        /// <inheritdoc/>
        public override TelemetryCollection Create(TelemetryEnumeration enumeration, TelemetryCollectionGroup group, int sequence, TelemetryCollectionFormat format) =>
            throw new NotImplementedException();

        /// <inheritdoc/>
        public override ValueTask<TelemetryCollection> CreateAsync(TelemetryEnumeration enumeration, TelemetryCollectionGroup group, int sequence, TelemetryCollectionFormat format, CancellationToken cancellationToken) =>
            throw new NotImplementedException();

        /// <inheritdoc/>
        public override void MarkReady(TelemetryCollectionSet collections) => throw new NotImplementedException();

        /// <inheritdoc/>
        public override ValueTask MarkReadyAsync(TelemetryCollectionSet collections, CancellationToken cancellationToken) => throw new NotImplementedException();

        /// <inheritdoc/>
        public override void Recover(TelemetryCollectionHandler handler) => throw new NotImplementedException();

        /// <inheritdoc/>
        public override ValueTask RecoverAsync(TelemetryCollectionHandler handler, CancellationToken cancellationToken = default) => throw new NotImplementedException();

        /// <summary>
        /// Collections whose buffers still exist (not deleted), for tests
        /// </summary>
        public int BufferCount => throw new NotImplementedException();
    }
}
