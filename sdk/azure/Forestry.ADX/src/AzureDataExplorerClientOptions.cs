using System.ClientModel.Primitives;

namespace Forestry.ADX
{
    /// <summary>
    /// Options of an <see cref="AzureDataExplorerClient"/>: System.ClientModel's pipeline options (retries,
    /// transport, network timeout, policies) and upload options by name
    /// </summary>
    public class AzureDataExplorerClientOptions : ClientPipelineOptions
    {
        /// <summary>
        /// Upload options by name, e.g. a preset a bridge package adds for one kind of document. Add them before the
        /// client is used
        /// </summary>
        public IDictionary<string, UploadOptions> Uploads { get; } = new Dictionary<string, UploadOptions>(StringComparer.Ordinal);

        /// <summary>
        /// The clock of manifest leases: waiting for another upload's lease and renewing the client's own. Internal, so
        /// tests can move it instead of sleeping (ADX spec 003, research R6, R13)
        /// </summary>
        internal TimeProvider TimeProvider { get; set; } = TimeProvider.System;

        /// <summary>
        /// The random source spreading the waits for another process's manifest lease ("equal jitter"). Internal, so
        /// tests can fix the waits (ADX spec 004, research R3); shared by the client's uploads, so it must be thread-safe
        /// </summary>
        internal Random Random { get; set; } = Random.Shared;
    }
}
