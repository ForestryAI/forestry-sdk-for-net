namespace Forestry.ADX
{
    /// <summary>
    /// What uploading one document did
    /// </summary>
    public sealed class UploadResult
    {
        internal UploadResult(
            IReadOnlyList<UploadedBlob> blobs,
            IReadOnlyDictionary<Type, long> ignored,
            IReadOnlyDictionary<Type, long>? copies = null,
            IReadOnlyList<UploadedManifest>? manifests = null)
        {
            Blobs = blobs;
            Ignored = ignored;
            Copies = copies ?? new Dictionary<Type, long>();
            Manifests = manifests ?? [];
        }

        /// <summary>
        /// The document's blobs, in the order their first telemetries were read. Check each one's
        /// <see cref="UploadedBlob.ResponseType"/>: a refused commit does not throw
        /// </summary>
        public IReadOnlyList<UploadedBlob> Blobs { get; }

        /// <summary>
        /// How many telemetries were not stored by choice, by type: those the blob definition gives no partition, and
        /// those an <see cref="IdentityReaction.Ignore"/> reaction left out
        /// </summary>
        public IReadOnlyDictionary<Type, long> Ignored { get; }

        /// <summary>
        /// How many telemetries were not stored because they were stored before, by type: copies whose key is in their
        /// manifest, and the telemetries following them. Empty without an identification (ADX spec 003, research R9)
        /// </summary>
        public IReadOnlyDictionary<Type, long> Copies { get; }

        /// <summary>
        /// The manifests the upload held, in the order their first telemetries were read; empty without an
        /// identification
        /// </summary>
        public IReadOnlyList<UploadedManifest> Manifests { get; }
    }

    /// <summary>
    /// A manifest an upload held (ADX spec 003, research R9)
    /// </summary>
    public sealed class UploadedManifest
    {
        internal UploadedManifest()
        {
        }

        /// <summary>
        /// The manifest's name within the container, e.g. <c>manifest/forestry-ai/03687424-EX=2DH01.json</c>
        /// </summary>
        public required string Name { get; init; }

        /// <summary>
        /// How many keys the upload added to it
        /// </summary>
        public long Added { get; init; }

        /// <summary>
        /// Whether it was saved: only after every blob was committed (research R7)
        /// </summary>
        public bool Saved { get; init; }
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
