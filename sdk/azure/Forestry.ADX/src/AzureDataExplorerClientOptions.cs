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
    }
}
