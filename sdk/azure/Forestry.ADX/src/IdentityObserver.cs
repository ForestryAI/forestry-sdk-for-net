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
    /// Only telemetries the blob definition stores reach the identification. A key listed with another fingerprint is
    /// stored and its fingerprint added; User Story 2 adds the event and <see cref="UploadOptions.FingerprintMismatch"/>.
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
        /// The keys decided but not yet completed, by manifest and key: whether each is stored
        /// </summary>
        private readonly Dictionary<(string Manifest, string Key), bool> _open = [];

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

            if (identification.Identify(value) is not { } identity)
            {
                await InvalidIdentityAsync(value, partition, cancellationToken).ConfigureAwait(false);
                return;
            }

            LeasedManifest manifest = await GetManifestAsync(identity.Scope, cancellationToken).ConfigureAwait(false);
            (string, string) open = (manifest.Name, identity.Key);

            if (!_open.TryGetValue(open, out bool stored))
            {
                stored = Decide(manifest.Manifest, identity);
            }

            if (identity.IsFollower)
            {
                _open[open] = stored;
            }
            else
            {
                _open.Remove(open);

                if (stored && manifest.Manifest.Add(identity.Key, identity.Fingerprint))
                {
                    manifest.Added++;
                }
            }

            if (stored)
            {
                await telemetries.WriteAsync(value, partition, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                Type telemetryType = value.GetType();
                _copies[telemetryType] = _copies.GetValueOrDefault(telemetryType) + 1;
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
        /// A key not listed is stored; a listed one is a copy when its fingerprint is listed too, or when the identification
        /// gives none
        /// </summary>
        private static bool Decide(Manifest manifest, TelemetryIdentity identity)
        {
            if (manifest.Find(identity.Key) is not { } fingerprints)
            {
                return true;
            }

            if (identity.Fingerprint is null || fingerprints.Contains(identity.Fingerprint, StringComparer.Ordinal))
            {
                return false;
            }

            // a likely wipe: stored, as FingerprintMismatch's default Set (User Story 2 adds the event and the reactions)
            return true;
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
