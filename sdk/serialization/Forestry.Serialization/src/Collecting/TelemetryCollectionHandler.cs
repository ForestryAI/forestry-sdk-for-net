namespace Forestry.Serialization.Collecting
{
    /// <summary>
    /// Receives each document's collections, once, after the document has been read completely, and owns them from
    /// then on: keeps or deletes each (spec 006 research R75). The enumeration's synchronous end calls
    /// <see cref="Handle"/>, its asynchronous end <see cref="HandleAsync"/>, and waits for it, so a slow handler slows
    /// the enumeration instead of filling memory or disk
    /// </summary>
    /// <remarks>
    /// When a handler throws, every collection of the set not already deleted is kept, and the exception reaches the
    /// developer where the enumeration ended. Collections a handler neither keeps nor deletes stay where they are.
    /// </remarks>
    public abstract class TelemetryCollectionHandler
    {
        /// <summary>
        /// A handler
        /// </summary>
        protected TelemetryCollectionHandler()
        {
        }

        /// <summary>
        /// Keeps every collection: the default
        /// </summary>
        public static TelemetryCollectionHandler Keep => throw new NotImplementedException();

        /// <summary>
        /// Take a document's collections, on the synchronous path
        /// </summary>
        /// <param name="collections"></param>
        public abstract void Handle(TelemetryCollectionSet collections);

        /// <summary>
        /// Take a document's collections, on the asynchronous path
        /// </summary>
        /// <param name="collections"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        public abstract ValueTask HandleAsync(TelemetryCollectionSet collections, CancellationToken cancellationToken);
    }
}
