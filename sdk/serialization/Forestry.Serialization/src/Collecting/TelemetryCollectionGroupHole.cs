namespace Forestry.Serialization.Collecting
{
    /// <summary>
    /// One hole of the interpolated string that formed a group's name, in order (spec 006 research R72): its format,
    /// its formatted text and its value's type. With <c>$"{stem.HarvestingCreationTime:yyyy-MM}/{stem.OperationalContractNumber}"</c>
    /// the holes are (<c>yyyy-MM</c>, <c>2026-11</c>, <see cref="DateTimeOffset"/>) and (null, <c>K-001</c>,
    /// <see cref="string"/>). A format may write them into its metadata; a client turns them into partition paths and
    /// columns, naming them as it declared them
    /// </summary>
    /// <param name="Format">The hole's format (after <c>:</c>); null for none</param>
    /// <param name="Text">The value formatted with <paramref name="Format"/>, invariant culture</param>
    /// <param name="ValueType">The type of the value that filled the hole</param>
    public sealed record TelemetryCollectionGroupHole(string? Format, string Text, Type ValueType);
}
