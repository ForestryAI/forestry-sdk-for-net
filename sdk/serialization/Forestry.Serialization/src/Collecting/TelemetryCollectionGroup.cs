namespace Forestry.Serialization.Collecting
{
    /// <summary>
    /// What may go in a collection and why: a name, the telemetry types it accepts, and the holes of the
    /// interpolated key that formed its name, if any (spec 006 research R72). A grouping puts each
    /// telemetry in a group; a group fills one collection, or several when its limits are reached
    /// </summary>
    /// <remarks>
    /// Groups with equal names, types and holes are the same group. "Accepts" compares the exact type: a group
    /// accepting <c>Stem</c> does not accept a class deriving from it (unlike <see cref="Telemetry.Is{T}"/>).
    /// Forestry.Serialization knows no partitions; a client turns a group's holes into partitions.
    /// </remarks>
    public sealed class TelemetryCollectionGroup : IEquatable<TelemetryCollectionGroup>
    {
        /// <summary>
        /// A group
        /// </summary>
        /// <param name="name">Path-safe: letters, digits, <c>-</c>, <c>_</c>, <c>.</c>, <c>=</c>, and <c>/</c>
        /// between non-empty segments; no <c>..</c>; not empty</param>
        /// <param name="telemetryTypes">The exact telemetry types it accepts; none or null for any</param>
        /// <param name="holes">The holes of the interpolated key that formed its name, in order; none or null for
        /// none</param>
        /// <exception cref="ArgumentException"><paramref name="name"/> is not path-safe, or a type is not a
        /// telemetry class</exception>
        public TelemetryCollectionGroup(string name, IEnumerable<Type>? telemetryTypes = null, IEnumerable<TelemetryCollectionGroupHole>? holes = null) =>
            throw new NotImplementedException();

        /// <summary>
        /// The group's name, used in collection names (e.g. <c>Stem.1.jsonl</c>)
        /// </summary>
        public string Name => throw new NotImplementedException();

        /// <summary>
        /// The exact telemetry types the group accepts; empty for any
        /// </summary>
        public IReadOnlyList<Type> TelemetryTypes => throw new NotImplementedException();

        /// <summary>
        /// The holes of the interpolated key that formed the group's name, in order (format, text, value type); empty
        /// for the package's groupings
        /// </summary>
        public IReadOnlyList<TelemetryCollectionGroupHole> Holes => throw new NotImplementedException();

        /// <summary>
        /// Whether a telemetry of exactly <typeparamref name="T"/> may go in the group
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <returns></returns>
        public bool Accepts<T>() where T : Telemetry => throw new NotImplementedException();

        /// <summary>
        /// Whether a telemetry of exactly <paramref name="telemetryType"/> may go in the group
        /// </summary>
        /// <param name="telemetryType"></param>
        /// <returns></returns>
        public bool Accepts(Type telemetryType) => throw new NotImplementedException();

        /// <inheritdoc/>
        public bool Equals(TelemetryCollectionGroup? other) => throw new NotImplementedException();

        /// <inheritdoc/>
        public override bool Equals(object? obj) => obj is TelemetryCollectionGroup other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => throw new NotImplementedException();

        /// <inheritdoc/>
        public override string ToString() => Name;
    }
}
