namespace Forestry.Serialization.Collecting
{
    /// <summary>
    /// Collections in files under a root folder, surviving a crash (spec 006 research R74): one folder per document,
    /// <c>pending/{enumeration id}/</c> while it is read, <c>ready/{enumeration id}/</c> with a
    /// <c>collections.json</c> manifest once read completely, and <c>kept/{enumeration id}/</c> for collections a
    /// handler kept. Files are named <c>{group name}.{sequence}{extension}</c>
    /// </summary>
    public sealed class FileTelemetryCollectionFactory : TelemetryCollectionFactory
    {
        /// <summary>
        /// A factory of collections under <paramref name="root"/>
        /// </summary>
        /// <param name="root">The root folder; created when missing</param>
        public FileTelemetryCollectionFactory(string root) => throw new NotImplementedException();

        /// <summary>
        /// The root folder
        /// </summary>
        public string Root => throw new NotImplementedException();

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
    }
}
