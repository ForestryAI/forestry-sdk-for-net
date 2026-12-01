namespace Forestry.Serialization.Collecting
{
    /// <summary>
    /// How a collection's bytes are written, as the format states it (spec 006 research R76): e.g.
    /// <c>application/jsonl</c>, <c>.jsonl.gz</c>, <c>gzip</c>
    /// </summary>
    /// <param name="ContentType">The content (media) type, e.g. <c>application/jsonl</c></param>
    /// <param name="Extension">The file extension, with its dot; empty for none</param>
    /// <param name="ContentEncoding">The content encoding (e.g. <c>gzip</c>); null for none</param>
    public sealed record TelemetryCollectionFormat(string ContentType, string Extension, string? ContentEncoding);
}
