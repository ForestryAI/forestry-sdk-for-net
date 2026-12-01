namespace Forestry.Serialization.Collecting
{
    /// <summary>
    /// Creates a group's collections with their buffers (spec 006 research R74): in memory
    /// (<see cref="MemoryTelemetryCollectionFactory"/>), in files (<see cref="FileTelemetryCollectionFactory"/>),
    /// or elsewhere through a factory of one's own
    /// </summary>
    public abstract class TelemetryCollectionFactory
    {
        /// <summary>
        /// A factory
        /// </summary>
        protected TelemetryCollectionFactory()
        {
        }

        /// <summary>
        /// A new, open collection of <paramref name="group"/> for <paramref name="enumeration"/>'s document
        /// </summary>
        /// <param name="enumeration">The document's enumeration; its id keeps documents apart</param>
        /// <param name="group">The collection's group</param>
        /// <param name="sequence">1, 2, … within the group in this document</param>
        /// <param name="format">How the collection's bytes are written</param>
        /// <returns></returns>
        public abstract TelemetryCollection Create(TelemetryEnumeration enumeration, TelemetryCollectionGroup group, int sequence, TelemetryCollectionFormat format);

        /// <summary>
        /// As <see cref="Create"/>, asynchronously
        /// </summary>
        /// <param name="enumeration"></param>
        /// <param name="group"></param>
        /// <param name="sequence"></param>
        /// <param name="format"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        public abstract ValueTask<TelemetryCollection> CreateAsync(TelemetryEnumeration enumeration, TelemetryCollectionGroup group, int sequence, TelemetryCollectionFormat format, CancellationToken cancellationToken);

        /// <summary>
        /// The document of <paramref name="collections"/> was read completely and every collection is sealed: make
        /// them ready, so a crash from here on hands them on at <see cref="Recover"/> rather than deleting them
        /// </summary>
        /// <param name="collections"></param>
        public abstract void MarkReady(TelemetryCollectionSet collections);

        /// <summary>
        /// As <see cref="MarkReady"/>, asynchronously
        /// </summary>
        /// <param name="collections"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        public abstract ValueTask MarkReadyAsync(TelemetryCollectionSet collections, CancellationToken cancellationToken);

        /// <summary>
        /// After a stop: delete every document not read completely, and hand each document read completely but not
        /// yet handled to <paramref name="handler"/> as one set; collections kept stay as they are. Call it at start;
        /// a factory never calls a handler on its own
        /// </summary>
        /// <param name="handler"></param>
        public abstract void Recover(TelemetryCollectionHandler handler);

        /// <summary>
        /// As <see cref="Recover"/>, asynchronously
        /// </summary>
        /// <param name="handler"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        public abstract ValueTask RecoverAsync(TelemetryCollectionHandler handler, CancellationToken cancellationToken = default);
    }
}
