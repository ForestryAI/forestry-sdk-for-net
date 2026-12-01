namespace Forestry.Serialization.Collecting
{
    /// <summary>
    /// Where a <see cref="TelemetryCollection"/> is in its life (spec 006 data model)
    /// </summary>
    public enum TelemetryCollectionState
    {
        /// <summary>
        /// Telemetries are being written to it
        /// </summary>
        Open,

        /// <summary>
        /// Full, or its document read: complete, waiting for the document's end
        /// </summary>
        Sealed,

        /// <summary>
        /// Its document was read completely; handed, or about to be handed, to the handler
        /// </summary>
        Ready,

        /// <summary>
        /// Kept by the handler (or the default handler)
        /// </summary>
        Kept,

        /// <summary>
        /// Deleted, by the handler or because its document was abandoned
        /// </summary>
        Deleted
    }
}
