namespace Forestry.Serialization.Collecting
{
    /// <summary>
    /// Puts each telemetry in a <see cref="TelemetryCollectionGroup"/> (spec 006 research R72). The package's
    /// groupings are <see cref="Any"/> and <see cref="FromType"/>; others, such as by members of the telemetries
    /// for a client's partitions, derive from it
    /// </summary>
    public abstract class TelemetryCollectionGrouping
    {
        /// <summary>
        /// A grouping
        /// </summary>
        protected TelemetryCollectionGrouping()
        {
        }

        /// <summary>
        /// One group, named <c>collection</c>, accepting any telemetry type: a document's telemetries in the order
        /// they were serialized. JSON Lines' default
        /// </summary>
        public static TelemetryCollectionGrouping Any => throw new NotImplementedException();

        /// <summary>
        /// One group per exact telemetry type, named after the type and accepting only it. The default of a format
        /// with one schema per output (e.g. Parquet)
        /// </summary>
        public static TelemetryCollectionGrouping FromType => throw new NotImplementedException();

        /// <summary>
        /// The group <paramref name="telemetry"/> goes in. Groups are compared by value, so a grouping may build a
        /// new one per telemetry
        /// </summary>
        /// <param name="telemetry"></param>
        /// <returns></returns>
        public abstract TelemetryCollectionGroup GroupOf(Telemetry telemetry);
    }
}
