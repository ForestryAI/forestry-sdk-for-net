namespace Forestry.ADX
{
    /// <summary>
    /// What uploading one document did
    /// </summary>
    public sealed class UploadResult
    {
        internal UploadResult(IReadOnlyList<UploadedBlob> blobs, IReadOnlyDictionary<Type, long> ignored)
        {
            Blobs = blobs;
            Ignored = ignored;
        }

        /// <summary>
        /// The document's blobs, in the order their first telemetries were read. Check each one's
        /// <see cref="UploadedBlob.ResponseType"/>: a refused commit does not throw
        /// </summary>
        public IReadOnlyList<UploadedBlob> Blobs { get; }

        /// <summary>
        /// How many telemetries were not stored by choice, by type: those the blob definition gives no partition
        /// </summary>
        public IReadOnlyDictionary<Type, long> Ignored { get; }
    }

    /// <summary>
    /// A blob of an uploaded document, and Blob Storage's response to its commit
    /// </summary>
    public sealed class UploadedBlob
    {
        internal UploadedBlob()
        {
        }

        /// <summary>
        /// The blob's name within the container, with its path and extension
        /// </summary>
        public required string Name { get; init; }

        /// <summary>
        /// The type of the telemetries it holds
        /// </summary>
        public required Type TelemetryType { get; init; }

        /// <summary>
        /// The sequence value of its first telemetry
        /// </summary>
        public long? First { get; init; }

        /// <summary>
        /// The sequence value of its last telemetry
        /// </summary>
        public long? Last { get; init; }

        /// <summary>
        /// How many telemetries it holds
        /// </summary>
        public long Count { get; init; }

        /// <summary>
        /// The kind of response Blob Storage gave when the blob was committed
        /// </summary>
        public UploadResponseType ResponseType { get; init; }

        /// <summary>
        /// The HTTP status when <see cref="UploadResponseType.NotCommitted"/>; null when no response came
        /// </summary>
        public int? Status { get; init; }

        /// <summary>
        /// Blob Storage's error code when <see cref="UploadResponseType.NotCommitted"/>, e.g.
        /// <c>AuthorizationPermissionMismatch</c>; null when no response came
        /// </summary>
        public string? ErrorCode { get; init; }
    }

    /// <summary>
    /// The kinds of response to committing a blob
    /// </summary>
    public enum UploadResponseType
    {
        /// <summary>
        /// The blob was committed: ADX can read it
        /// </summary>
        Committed,

        /// <summary>
        /// A blob of that name was there already, and was left as it is
        /// </summary>
        AlreadyUploaded,

        /// <summary>
        /// The commit was refused or failed after its retries: ADX cannot see the telemetries
        /// </summary>
        NotCommitted
    }
}
