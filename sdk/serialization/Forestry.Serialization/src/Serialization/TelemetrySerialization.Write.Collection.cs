namespace Forestry.Serialization
{
    public static partial class TelemetrySerialization
    {
        /// <summary>
        /// Write one telemetry into its group's collection, in its enumeration (spec 006 US1, research R70). Collections
        /// must be switched on (<see cref="SerializeOptions.Collecting"/>); the telemetry's enumeration hands its
        /// document's collections on when it completes, or deletes them
        /// </summary>
        /// <param name="telemetry">A telemetry of a type added to <paramref name="options"/>, with a running enumeration</param>
        /// <param name="options">A format's serialize options with collections switched on; locked on first use</param>
        /// <exception cref="InvalidOperationException">Collections are off; the telemetry has no enumeration, or it
        /// has ended; its group does not accept its type; its type was not added, or a member cannot be written;
        /// nothing is written</exception>
        public static void Serialize(Telemetry telemetry, SerializeOptions options) => throw new NotImplementedException();

        /// <summary>
        /// Write telemetries, one at a time, into their groups' collections, as <see cref="Serialize(Telemetry, SerializeOptions)"/>
        /// </summary>
        /// <param name="telemetries">Telemetries of types added to <paramref name="options"/>, each with a running
        /// enumeration</param>
        /// <param name="options">A format's serialize options with collections switched on; locked on first use</param>
        /// <exception cref="InvalidOperationException">As <see cref="Serialize(Telemetry, SerializeOptions)"/></exception>
        public static void Serialize(IEnumerable<Telemetry> telemetries, SerializeOptions options) => throw new NotImplementedException();

        /// <summary>
        /// As <see cref="Serialize(Telemetry, SerializeOptions)"/>, asynchronously
        /// </summary>
        /// <param name="telemetry"></param>
        /// <param name="options"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        /// <exception cref="InvalidOperationException">As <see cref="Serialize(Telemetry, SerializeOptions)"/></exception>
        public static ValueTask SerializeAsync(Telemetry telemetry, SerializeOptions options, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        /// <summary>
        /// As <see cref="Serialize(IEnumerable{Telemetry}, SerializeOptions)"/>, asynchronously
        /// </summary>
        /// <param name="telemetries"></param>
        /// <param name="options"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        /// <exception cref="InvalidOperationException">As <see cref="Serialize(Telemetry, SerializeOptions)"/></exception>
        public static Task SerializeAsync(IAsyncEnumerable<Telemetry> telemetries, SerializeOptions options, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();
    }
}
