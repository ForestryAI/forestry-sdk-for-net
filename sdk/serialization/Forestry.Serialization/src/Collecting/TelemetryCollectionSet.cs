using System.Collections;

namespace Forestry.Serialization.Collecting
{
    /// <summary>
    /// The collections of one document (one enumeration), in the order they were created (spec 006 research R73):
    /// kept in the enumeration while it runs, and handed to the <see cref="TelemetryCollectionHandler"/> once, when
    /// the document has been read completely, or deleted when it was not
    /// </summary>
    public sealed class TelemetryCollectionSet : IReadOnlyCollection<TelemetryCollection>
    {
        internal TelemetryCollectionSet() => throw new NotImplementedException();

        /// <summary>
        /// The enumeration (document) the collections belong to
        /// </summary>
        public Guid EnumerationId => throw new NotImplementedException();

        /// <summary>
        /// The groups with at least one collection, in order of first use
        /// </summary>
        public IReadOnlyList<TelemetryCollectionGroup> Groups => throw new NotImplementedException();

        /// <summary>
        /// A group's collections, by sequence; empty when it has none
        /// </summary>
        /// <param name="group"></param>
        /// <returns></returns>
        public IReadOnlyList<TelemetryCollection> InGroup(TelemetryCollectionGroup group) => throw new NotImplementedException();

        /// <summary>
        /// Number of collections
        /// </summary>
        public int Count => throw new NotImplementedException();

        /// <summary>
        /// Whole telemetries over all collections
        /// </summary>
        public long TelemetryCount => throw new NotImplementedException();

        /// <summary>
        /// Bytes over all collections' buffers
        /// </summary>
        public long Size => throw new NotImplementedException();

        /// <summary>
        /// Keep every collection not deleted
        /// </summary>
        public void KeepAll() => throw new NotImplementedException();

        /// <summary>
        /// As <see cref="KeepAll"/>, asynchronously
        /// </summary>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        public ValueTask KeepAllAsync(CancellationToken cancellationToken = default) => throw new NotImplementedException();

        /// <summary>
        /// Delete every collection
        /// </summary>
        public void DeleteAll() => throw new NotImplementedException();

        /// <summary>
        /// As <see cref="DeleteAll"/>, asynchronously
        /// </summary>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        public ValueTask DeleteAllAsync(CancellationToken cancellationToken = default) => throw new NotImplementedException();

        /// <inheritdoc/>
        public IEnumerator<TelemetryCollection> GetEnumerator() => throw new NotImplementedException();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
