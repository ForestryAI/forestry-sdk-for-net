namespace Forestry.ADX
{
    /// <summary>
    /// The names of Forestry.ADX's diagnostics, to listen to them with an <c>EventListener</c> or <c>dotnet-counters</c>
    /// (ADX spec 003, research R14)
    /// </summary>
    public static class AzureDataExplorerDiagnostics
    {
        /// <summary>
        /// The event source's name
        /// </summary>
        public const string EventSourceName = "Forestry-ADX";

        /// <summary>
        /// The event written when a key listed in a manifest comes with another fingerprint: a likely wipe of the
        /// machine's computer. It names the identification, the manifest, the key, the fingerprints and the reaction,
        /// never a credential
        /// </summary>
        public const string FingerprintMismatchEventName = "FingerprintMismatch";

        /// <summary>
        /// The counter of <see cref="FingerprintMismatchEventName"/> events
        /// </summary>
        public const string FingerprintMismatchCounterName = "fingerprint-mismatch";
    }
}
