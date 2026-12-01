namespace Forestry.Serialization.Collecting
{
    /// <summary>
    /// A member of the telemetries that defined a <see cref="TelemetryCollectionGroup"/>, with its value
    /// (spec 006 research R72), e.g. (<c>HarvestingCreationTime</c>, <c>month</c>, <c>2026-11</c>). A format may
    /// write keys into its metadata; a client may turn them into partition paths and columns
    /// </summary>
    /// <param name="Member">The member's name</param>
    /// <param name="Form">How the value was formed from the member (e.g. <c>month</c>); null for as is</param>
    /// <param name="Value">The formatted value</param>
    public sealed record TelemetryCollectionGroupKey(string Member, string? Form, string Value);
}
