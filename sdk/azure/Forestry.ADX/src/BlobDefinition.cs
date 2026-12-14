using Forestry.Serialization;

namespace Forestry.ADX
{
    /// <summary>
    /// Defines which blob each telemetry of a document goes to. Implemented per kind of document, e.g. by a bridge
    /// package for a standard
    /// </summary>
    /// <remarks>
    /// Every upload has an instance of its own (<see cref="UploadOptions.CreateBlobDefinition"/>), used by one
    /// deserialization at a time.
    /// </remarks>
    public abstract class BlobDefinition
    {
        /// <summary>
        /// The partition a telemetry belongs to, or null to ignore it: it is not stored, and is counted in <see cref="UploadResult.Ignored"/>. Called for every telemetry, so
        /// return the same instance for the same partition: each instance gets blobs of its own
        /// </summary>
        /// <param name="telemetry">A telemetry of the document</param>
        /// <returns>The partition, or null</returns>
        public abstract BlobPartition? GetPartition(Telemetry telemetry);
    }

    /// <summary>
    /// A partition of the collected telemetries: a folder in the container, and the names of the blobs in it
    /// </summary>
    /// <remarks>
    /// Paths and names may hold only <c>a-z</c>, <c>A-Z</c>, <c>0-9</c>, <c>=</c>, <c>/</c>, <c>-</c> and <c>.</c>, and no empty,
    /// <c>.</c> or <c>..</c> folder. Anything else fails the upload, and nothing is committed.
    /// </remarks>
    public abstract class BlobPartition
    {
        /// <summary>
        /// The folder within the container, e.g. <c>stem/year=2026/month=12/day=02/contract=A</c>: what an ADX external
        /// table declares its partitions over
        /// </summary>
        public abstract string Path { get; }

        /// <summary>
        /// The name of a blob, without its extension, from the first telemetry it will hold. Called once per blob,
        /// before anything is sent
        /// </summary>
        /// <remarks>
        /// <para>
        /// The name must tell documents apart, e.g. <c>{source}-{document creation time}-{first sequence value}</c>. The
        /// same document uploaded again then gets the same name and is not stored twice, while a later document gets a
        /// name of its own and loses nothing.
        /// </para>
        /// <para>
        /// A name alone is not safe against duplicates: telemetries repeated in a later document are stored again.
        /// </para>
        /// </remarks>
        /// <param name="first">The first telemetry of the blob</param>
        /// <returns>The name</returns>
        public abstract string GetBlobName(Telemetry first);

        /// <summary>
        /// A telemetry's number within its source, e.g. a stem key. The first and last of a blob are kept in its
        /// metadata, in the order read; they need not be a range
        /// </summary>
        /// <param name="telemetry">A telemetry of this partition</param>
        /// <returns>The sequence value</returns>
        public abstract long GetSequence(Telemetry telemetry);
    }
}
