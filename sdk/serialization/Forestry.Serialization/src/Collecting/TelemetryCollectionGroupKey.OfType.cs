namespace Forestry.Serialization.Collecting
{
    /// <summary>
    /// Writes a <typeparamref name="TTelemetry"/>'s group key with an interpolated string (spec 006 research R72), e.g.
    /// <c>(stem, key) => key.Write($"{stem.HarvestingCreationTime:yyyy-MM}/{stem.OperationalContractNumber}")</c>
    /// </summary>
    /// <typeparam name="TTelemetry"></typeparam>
    /// <param name="telemetry">The telemetry to group</param>
    /// <param name="key">Where the key is written</param>
    public delegate void TelemetryCollectionGroupKeyFormatter<TTelemetry>(TTelemetry telemetry, TelemetryCollectionGroupKeyWriter key)
        where TTelemetry : Telemetry;

    /// <summary>
    /// A group key for telemetries of exactly <typeparamref name="TTelemetry"/>, declared once and kept by a grouping
    /// (spec 006 research R72). For each telemetry it writes the key into a reused buffer and returns the cached group
    /// whose name is that text, creating it only for the first telemetry with that text: no allocation per telemetry
    /// once a group exists. The text is the group's identity, so the format reduces values (e.g. <c>yyyy-MM</c> puts
    /// every day of a month in one group)
    /// </summary>
    /// <typeparam name="TTelemetry">The telemetry type the key groups; its groups accept exactly this type</typeparam>
    public sealed class TelemetryCollectionGroupKey<TTelemetry> where TTelemetry : Telemetry
    {
        /// <summary>
        /// A key written by <paramref name="formatter"/>
        /// </summary>
        /// <param name="formatter">Writes a telemetry's key with an interpolated string</param>
        public TelemetryCollectionGroupKey(TelemetryCollectionGroupKeyFormatter<TTelemetry> formatter) => throw new NotImplementedException();

        /// <summary>
        /// The group <paramref name="telemetry"/> goes in: named by its key's text, with the key's holes, accepting
        /// exactly <typeparamref name="TTelemetry"/>
        /// </summary>
        /// <param name="telemetry"></param>
        /// <returns></returns>
        /// <exception cref="ArgumentException">The key's text is not a path-safe group name</exception>
        public TelemetryCollectionGroup GroupOf(TTelemetry telemetry) => throw new NotImplementedException();
    }
}
