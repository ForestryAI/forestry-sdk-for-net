using Forestry.Serialization;
using Forestry.Serialization.Observing;

namespace Forestry.ADX
{
    /// <summary>
    /// Leaves out what an upload stored before (ADX spec 003): wraps the upload's <see cref="TelemetryObserver"/>,
    /// passing on what is new and counting the copies (research R1, R2, R10)
    /// </summary>
    /// <remarks>
    /// <para>
    /// The first telemetry of a key decides whether the key is stored or a copy: in Harvesting the butt log, or a stem
    /// without logs. Later telemetries of the key follow that decision at once, so nothing is held (FR-013). The key is
    /// recorded in its manifest when its identified telemetry completes, the stem.
    /// </para>
    /// <para>
    /// Only telemetries the blob definition stores reach the identification. A key listed with another fingerprint, a
    /// likely wipe, writes the <see cref="AzureDataExplorerDiagnostics.FingerprintMismatchEventName"/> event, then
    /// reacts by <see cref="UploadOptions.FingerprintMismatch"/> (R14).
    /// </para>
    /// </remarks>
    internal sealed class IdentityObserver(
        TelemetryObserver telemetries,
        TelemetryIdentification identification,
        ManifestLeases manifests,
        UploadOptions options) : IAsyncObserver<Telemetry>
    {
        /// <summary>
        /// The manifests held, by name
        /// </summary>
        private readonly Dictionary<string, LeasedManifest> _manifests = new(StringComparer.Ordinal);

        /// <summary>
        /// The keys decided but not yet completed, by manifest and key, with their decision
        /// </summary>
        private readonly Dictionary<(string Manifest, string Key), Decision> _open = [];

        private readonly Dictionary<Type, long> _copies = [];

        /// <summary>
        /// The last scope and its manifest: telemetries of one scope usually follow each other
        /// </summary>
        private (IReadOnlyList<string> Scope, LeasedManifest Manifest)? _last;

        /// <summary>
        /// The telemetries not stored because they were stored before, by type
        /// </summary>
        public IReadOnlyDictionary<Type, long> Copies => _copies;

        /// <summary>
        /// The manifests touched, in the order their scopes came, with what the upload did with them
        /// </summary>
        public IReadOnlyList<UploadedManifest> Manifests =>
        [
            .. manifests.Held.Select(leased => new UploadedManifest { Name = leased.Name, Added = leased.Added, Saved = leased.Saved })
        ];

        public async ValueTask OnNextAsync(Telemetry value, CancellationToken cancellationToken)
        {
            // what the blob definition ignores never reaches the identification (R1)
            if (telemetries.GetPartition(value) is not { } partition)
            {
                return;
            }

            // a lease lost in the background fails the upload before its commits (R6)
            manifests.ThrowIfLost();

            if (identification.Identify(value) is not { } identity)
            {
                await InvalidIdentityAsync(value, partition, cancellationToken).ConfigureAwait(false);
                return;
            }

            LeasedManifest manifest = await GetManifestAsync(identity.Scope, cancellationToken).ConfigureAwait(false);
            (string, string) open = (manifest.Name, identity.Key);

            if (!_open.TryGetValue(open, out Decision decision))
            {
                decision = Decide(manifest, identity);
            }

            if (identity.IsFollower)
            {
                _open[open] = decision;
            }
            else
            {
                _open.Remove(open);

                if (decision == Decision.Store && manifest.Manifest.Add(identity.Key, identity.Fingerprint))
                {
                    manifest.Added++;
                }
            }

            switch (decision)
            {
                case Decision.Store:
                    await telemetries.WriteAsync(value, partition, cancellationToken).ConfigureAwait(false);
                    break;
                case Decision.Copy:
                    Type telemetryType = value.GetType();
                    _copies[telemetryType] = _copies.GetValueOrDefault(telemetryType) + 1;
                    break;
                default:
                    telemetries.Ignore(value.GetType());
                    break;
            }
        }

        /// <summary>
        /// The document was read completely. A key still open, whose identified telemetry never came, is an invalid
        /// identity and reacts by
        /// <see cref="UploadOptions.InvalidIdentity"/>: <see cref="IdentityReaction.Fail"/> fails the upload; otherwise what
        /// passed on stays stored and the key is not recorded (R10)
        /// </summary>
        public async ValueTask OnCompletedAsync(CancellationToken cancellationToken)
        {
            if (_open.Count > 0 && options.InvalidIdentity == IdentityReaction.Fail)
            {
                ((string manifest, string key), _) = _open.First();
                InvalidDataException error = new(
                    $"Key '{key}' of manifest '{manifest}' was never completed by an identified telemetry ({_open.Count} key(s) open at the document's end). Nothing of the document was committed.");

                await telemetries.OnErrorAsync(error, cancellationToken).ConfigureAwait(false);
                throw error;
            }

            _open.Clear();
            await telemetries.OnCompletedAsync(cancellationToken).ConfigureAwait(false);
        }

        public ValueTask OnErrorAsync(Exception error, CancellationToken cancellationToken) =>
            telemetries.OnErrorAsync(error, cancellationToken);

        /// <summary>
        /// A key not listed, in the manifest or earlier in the upload, is stored; a listed one is a copy when its fingerprint
        /// is listed too, or when the identification gives none. Otherwise it is a likely wipe: the event is written, then
        /// <see cref="UploadOptions.FingerprintMismatch"/> decides (R14)
        /// </summary>
        /// <exception cref="InvalidDataException">A likely wipe, with <see cref="IdentityReaction.Fail"/></exception>
        private Decision Decide(LeasedManifest manifest, TelemetryIdentity identity)
        {
            if (manifest.Manifest.Find(identity.Key) is not { } fingerprints)
            {
                return Decision.Store;
            }

            if (identity.Fingerprint is null || fingerprints.Contains(identity.Fingerprint, StringComparer.Ordinal))
            {
                return Decision.Copy;
            }

            IdentityReaction reaction = options.FingerprintMismatch;
            AzureDataExplorerDiagnostics.Log.Source.Mismatch(
                identification.Name, manifest.Name, identity.Key, identity.Fingerprint, fingerprints, reaction);

            return reaction switch
            {
                IdentityReaction.Set => Decision.Store,
                IdentityReaction.Ignore => Decision.Ignore,
                _ => throw new InvalidDataException(
                    $"Key '{identity.Key}' of manifest '{manifest.Name}' came with fingerprint '{identity.Fingerprint}', listed with '{string.Join(", ", fingerprints)}': a likely wipe, and {nameof(UploadOptions.FingerprintMismatch)} is {nameof(IdentityReaction.Fail)}. Nothing of the document was committed.")
            };
        }

        private async ValueTask InvalidIdentityAsync(Telemetry value, BlobPartition partition, CancellationToken cancellationToken)
        {
            switch (options.InvalidIdentity)
            {
                case IdentityReaction.Ignore:
                    telemetries.Ignore(value.GetType());
                    break;
                case IdentityReaction.Set:
                    await telemetries.WriteAsync(value, partition, cancellationToken).ConfigureAwait(false);
                    break;
                default:
                    throw new InvalidDataException(
                        $"Identification '{identification.Name}' cannot place a telemetry of type {value.GetType().Name}. Nothing of the document was committed.");
            }
        }

        /// <summary>
        /// What happens to every telemetry of a key, decided by the first of them to come
        /// </summary>
        private enum Decision
        {
            /// <summary>
            /// Stored; recorded when the identified telemetry completes
            /// </summary>
            Store,

            /// <summary>
            /// Stored before: counted in <see cref="UploadResult.Copies"/>
            /// </summary>
            Copy,

            /// <summary>
            /// A likely wipe left out (<see cref="IdentityReaction.Ignore"/>): counted in <see cref="UploadResult.Ignored"/>
            /// </summary>
            Ignore
        }

        private async ValueTask<LeasedManifest> GetManifestAsync(IReadOnlyList<string> scope, CancellationToken cancellationToken)
        {
            if (_last is { } last && last.Scope.SequenceEqual(scope, StringComparer.Ordinal))
            {
                return last.Manifest;
            }

            string name = ManifestNames.Create(identification.Name, scope);

            if (!_manifests.TryGetValue(name, out LeasedManifest? manifest))
            {
                manifest = await manifests.AcquireAsync(name, scope, cancellationToken).ConfigureAwait(false);
                _manifests.Add(name, manifest);
            }

            _last = (scope, manifest);
            return manifest;
        }
    }
}
