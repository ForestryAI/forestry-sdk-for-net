using System.Diagnostics.Tracing;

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

        /// <summary>
        /// The event source <see cref="EventSourceName"/>, as Forestry.Raindrop's for its identities
        /// </summary>
        [EventSource(Name = EventSourceName)]
        internal sealed class Log : EventSource
        {
            public static readonly Log Source = new();

            private readonly IncrementingEventCounter _fingerprintMismatch;

            private Log()
            {
                _fingerprintMismatch = new IncrementingEventCounter(FingerprintMismatchCounterName, this)
                {
                    DisplayName = "Fingerprint Mismatch",
                    DisplayRateTimeScale = TimeSpan.FromSeconds(1)
                };
            }

            /// <summary>
            /// Counts a likely wipe and writes <see cref="FingerprintMismatchEventName"/> when listened to
            /// </summary>
            /// <param name="identification">The identification's name</param>
            /// <param name="manifest">The manifest's name: the escaped scope, never a URL</param>
            /// <param name="key">The key listed with other fingerprints</param>
            /// <param name="fingerprint">The fingerprint that came</param>
            /// <param name="listedFingerprints">The fingerprints listed, in order</param>
            /// <param name="reaction">What the upload does with it</param>
            [NonEvent]
            public void Mismatch(
                string identification, string manifest, string key, string fingerprint, IEnumerable<string> listedFingerprints, IdentityReaction reaction)
            {
                _fingerprintMismatch.Increment();

                if (IsEnabled(EventLevel.Warning, EventKeywords.All))
                {
                    FingerprintMismatch(identification, manifest, key, fingerprint, string.Join(", ", listedFingerprints), reaction.ToString());
                }
            }

            [Event(1, Level = EventLevel.Warning,
                Message = "Key '{2}' of manifest '{1}' came with fingerprint '{3}', listed with '{4}': a likely wipe ({5})")]
            private void FingerprintMismatch(
                string identification, string manifest, string key, string fingerprint, string listedFingerprints, string reaction) =>
                WriteEvent(1, identification, manifest, key, fingerprint, listedFingerprints, reaction);
        }
    }
}
