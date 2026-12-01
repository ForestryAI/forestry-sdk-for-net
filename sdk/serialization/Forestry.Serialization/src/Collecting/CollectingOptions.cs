using Forestry.Serialization.Writing;

namespace Forestry.Serialization.Collecting
{
    /// <summary>
    /// Collections switched on, set in <see cref="SerializeOptions.Collecting"/> (spec 006 research R71): which
    /// factory creates the collections, how telemetries are grouped, who takes each document's collections, and
    /// the limits of one collection. Grouping, buffering and handling are separate settings, since they vary
    /// independently
    /// </summary>
    public sealed class CollectingOptions
    {
        /// <summary>
        /// Creates the collections and their buffers; required
        /// </summary>
        public required TelemetryCollectionFactory Factory { get; init; }

        /// <summary>
        /// Puts each telemetry in a group; null for the format's default (JSON Lines:
        /// <see cref="TelemetryCollectionGrouping.Any"/>)
        /// </summary>
        public TelemetryCollectionGrouping? Grouping { get; init; }

        /// <summary>
        /// Takes each document's collections; <see cref="TelemetryCollectionHandler.Keep"/> when not set
        /// </summary>
        public TelemetryCollectionHandler? Handler { get; init; }

        /// <summary>
        /// The limits of one collection; null for <see cref="SerializeOptions.DefaultCollectionLimits"/>
        /// </summary>
        public TelemetryCollectionLimits? Limits { get; init; }

        /// <summary>
        /// Whether the end of the source (one document) ends its collections. Default true; false (collections
        /// spanning documents) is not supported yet and is refused when the options lock
        /// </summary>
        public bool EndOfSourceSeals { get; init; } = true;
    }
}
