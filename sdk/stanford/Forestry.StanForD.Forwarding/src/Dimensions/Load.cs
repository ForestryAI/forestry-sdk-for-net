using Forestry.Serialization;

namespace Forestry.StanForD.Forwarding
{
    /// <summary>
    /// One trip of the forwarder, from StanForD <c>Load</c>. Never comes out: its values are copied onto its partial
    /// loads, and it is kept only until the last of them (spec 004, R45)
    /// </summary>
    public sealed class Load : Telemetry
    {
        /// <summary>
        /// The trip's key, from StanForD <c>Load/LoadKey</c>: unique for its <c>MachineKey</c>
        /// </summary>
        /// <remarks>
        /// A <c>long</c>: some machines write 18 digits (spec 004, R41)
        /// </remarks>
        public long LoadKey { get; set; }

        /// <summary>
        /// The trip's number on its object, from StanForD <c>Load/LoadNumber</c>; some machines write the load key here
        /// </summary>
        public long LoadNumber { get; set; }

        /// <summary>
        /// Who drove, from StanForD <c>Load/OperatorKey</c>
        /// </summary>
        public int OperatorKey { get; set; }

        /// <summary>
        /// Metres driven since the previous unloading, from StanForD <c>Load/DistanceFromLastUnloading</c>; <c>null</c>
        /// when missing
        /// </summary>
        public int? DistanceFromLastUnloading { get; set; }

        /// <summary>
        /// When the load was unloaded, with the machine's local offset, from StanForD <c>Load/UnloadingTime</c>
        /// </summary>
        public DateTimeOffset UnloadingTime { get; set; }
    }
}
