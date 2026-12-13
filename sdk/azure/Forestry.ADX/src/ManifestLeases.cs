namespace Forestry.ADX
{
    /// <summary>
    /// The manifests one upload holds: each created when missing, leased, then read, when its scope's first telemetry
    /// comes; saved under its lease after every commit; released at the end, saved or not (ADX spec 003, research R6, R7)
    /// </summary>
    /// <remarks>
    /// User Story 1's part: a manifest another upload holds fails at once. Waiting for it and renewing leases come with
    /// User Story 3.
    /// </remarks>
    internal sealed class ManifestLeases(ManifestOperations operations, UploadOptions options, string identification)
    {
        private readonly List<LeasedManifest> _held = [];

        /// <summary>
        /// The manifests held, in the order their scopes' first telemetries came
        /// </summary>
        public IReadOnlyList<LeasedManifest> Held => _held;

        /// <summary>
        /// Creates the manifest when missing, leases it, and reads it
        /// </summary>
        /// <param name="name">The manifest's name (<see cref="ManifestNames.Create"/>)</param>
        /// <param name="scope">Its scope, as written</param>
        /// <param name="cancellationToken"></param>
        /// <exception cref="TimeoutException">Another upload holds the manifest</exception>
        /// <exception cref="InvalidDataException">The manifest is too large, of a newer version, or not readable</exception>
        public async Task<LeasedManifest> AcquireAsync(string name, IReadOnlyList<string> scope, CancellationToken cancellationToken)
        {
            await operations.CreateAsync(name, new Manifest(identification, scope).Write(), cancellationToken).ConfigureAwait(false);

            string leaseId = await operations.AcquireLeaseAsync(name, cancellationToken).ConfigureAwait(false)
                ?? throw new TimeoutException($"Manifest '{name}' is held by another upload. Nothing of the document was committed.");

            LeasedManifest leased = new(name, leaseId);
            _held.Add(leased);

            byte[] content = await operations.ReadAsync(name, options.MaxManifestSize, cancellationToken).ConfigureAwait(false);
            leased.Manifest = Manifest.Read(content, name);
            return leased;
        }

        /// <summary>
        /// Saves every manifest held under its lease, in order, once every commit succeeded. A save that fails, e.g. a
        /// lost lease, is reported in <see cref="LeasedManifest.Saved"/>, not thrown: the blobs are committed by then, and
        /// the next upload of the document stores them again, duplicates, never a loss (R7)
        /// </summary>
        public async Task SaveAsync()
        {
            foreach (LeasedManifest leased in _held)
            {
                try
                {
                    await operations.SaveAsync(leased.Name, leased.LeaseId, leased.Manifest.Write(), CancellationToken.None).ConfigureAwait(false);
                    leased.Saved = true;
                }
                catch (Exception)
                {
                    // reported as not saved
                }
            }
        }

        /// <summary>
        /// Releases every lease still held, saved or not. A release that fails is left to expire with its lease
        /// (<see cref="ManifestOperations.LeaseDuration"/>): the upload's outcome does not depend on it
        /// </summary>
        public async Task ReleaseAsync()
        {
            foreach (LeasedManifest leased in _held.Where(leased => !leased.Released))
            {
                try
                {
                    await operations.ReleaseLeaseAsync(leased.Name, leased.LeaseId, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    // the lease expires on its own
                }

                leased.Released = true;
            }
        }
    }

    /// <summary>
    /// A manifest an upload holds: its lease, its content in memory, and what the upload did with it
    /// </summary>
    internal sealed class LeasedManifest(string name, string leaseId)
    {
        public string Name { get; } = name;

        public string LeaseId { get; } = leaseId;

        public Manifest Manifest { get; set; } = null!;

        /// <summary>
        /// How many keys the upload added
        /// </summary>
        public long Added { get; set; }

        public bool Saved { get; set; }

        public bool Released { get; set; }
    }
}
