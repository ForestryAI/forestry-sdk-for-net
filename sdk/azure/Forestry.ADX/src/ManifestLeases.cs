using System.Runtime.ExceptionServices;

namespace Forestry.ADX
{
    /// <summary>
    /// The manifests one upload holds: each created when missing, leased, then read, when its scope's first telemetry
    /// comes; renewed while the upload runs; saved under its lease after every commit; released at the end, saved or not
    /// (ADX spec 003, research R6, R7)
    /// </summary>
    /// <remarks>
    /// Uploads of one client take their turn in the client's line for the manifest first (ADX spec 004, R1): without a
    /// deadline, or up to <see cref="UploadOptions.MaxManifestWait"/> for an upload already holding another manifest, so
    /// two uploads taking scopes in opposite orders cannot wait for each other forever. With its turn, an upload creates
    /// the manifest when missing and leases it; a lease another process holds is waited for, the pause doubling from
    /// 250 ms to 2 s and each wait drawn between half the pause and the pause, so waiting processes do not retry together
    /// (equal jitter, ADX spec 004, R3), until <see cref="UploadOptions.MaxManifestWait"/> counted from the turn (R2). The turns are passed
    /// on after the leases are released, whatever the upload's outcome. Waiting pauses the reading, since it happens while
    /// a telemetry is observed. Leases last 15 s: one timer per upload renews them all every 10 s, and they are renewed once more before
    /// the commits and before each save. A lease lost before the commits fails the upload; after them, its manifest is not
    /// saved (duplicates, never a loss). Times come from the client's <see cref="TimeProvider"/>.
    /// </remarks>
    internal sealed class ManifestLeases(
        ManifestOperations operations, ManifestQueue queue, UploadOptions options, string identification, TimeProvider time, Random random,
        UploadClock clock)
    {
        /// <summary>
        /// How often the held leases are renewed, well within <see cref="ManifestOperations.LeaseDuration"/>
        /// </summary>
        public static readonly TimeSpan RenewalInterval = TimeSpan.FromSeconds(10);

        /// <summary>
        /// The first pause before trying a manifest another process holds again; the wait is between half of it and all of it
        /// </summary>
        public static readonly TimeSpan FirstPause = TimeSpan.FromMilliseconds(250);

        /// <summary>
        /// The longest pause between two attempts; the wait is between half of it and all of it
        /// </summary>
        public static readonly TimeSpan LongestPause = TimeSpan.FromSeconds(2);

        private readonly List<LeasedManifest> _held = [];
        private readonly List<string> _turns = [];
        private readonly Lock _gate = new();
        private ITimer? _renewal;
        private Task _renewing = Task.CompletedTask;
        private ExceptionDispatchInfo? _lost;

        /// <summary>
        /// The manifests held, in the order their scopes' first telemetries came
        /// </summary>
        public IReadOnlyList<LeasedManifest> Held
        {
            get
            {
                lock (_gate)
                {
                    return [.. _held];
                }
            }
        }

        /// <summary>
        /// Takes the manifest's turn in the client's line, creates the manifest when missing, leases it, waiting while
        /// another process holds it, and reads it
        /// </summary>
        /// <param name="name">The manifest's name (<see cref="ManifestNames.Create"/>)</param>
        /// <param name="scope">Its scope, as written</param>
        /// <param name="cancellationToken">Cancels the waiting too</param>
        /// <exception cref="TimeoutException">Another process held the manifest longer than <see cref="UploadOptions.MaxManifestWait"/>, or,
        /// for an upload already holding a manifest, another upload of the client did</exception>
        /// <exception cref="InvalidDataException">The manifest is too large, of a newer version, or not readable</exception>
        public async Task<LeasedManifest> AcquireAsync(string name, IReadOnlyList<string> scope, CancellationToken cancellationToken)
        {
            ThrowIfLost();
            bool holdsAnother;

            lock (_gate)
            {
                holdsAnother = _turns.Count > 0;
            }

            // in the line, no deadline unless the upload holds another manifest, which could be what the others wait for (R1)
            long asked = clock.Start();
            await queue.TakeTurnAsync(name, holdsAnother ? options.MaxManifestWait : Timeout.InfiniteTimeSpan, time, cancellationToken).ConfigureAwait(false);
            clock.Add(UploadPhase.DocumentWait, asked);

            lock (_gate)
            {
                _turns.Add(name);
            }

            long turn = clock.Start();
            await operations.CreateAsync(name, new Manifest(identification, scope).Write(), cancellationToken).ConfigureAwait(false);

            long started = time.GetTimestamp();
            TimeSpan pause = FirstPause;
            string? leaseId;

            while ((leaseId = await operations.AcquireLeaseAsync(name, cancellationToken).ConfigureAwait(false)) is null)
            {
                TimeSpan remaining = options.MaxManifestWait - time.GetElapsedTime(started);

                if (remaining <= TimeSpan.Zero)
                {
                    throw new TimeoutException(
                        $"Manifest '{name}' was held by another process for longer than {nameof(UploadOptions.MaxManifestWait)} ({options.MaxManifestWait}); this client's own uploads were not the cause. Nothing of the document was committed.");
                }

                // equal jitter: half the pause, plus up to half again at random (R3)
                TimeSpan wait = pause / 2 + pause / 2 * random.NextDouble();
                await Task.Delay(wait < remaining ? wait : remaining, time, cancellationToken).ConfigureAwait(false);
                pause = pause * 2 < LongestPause ? pause * 2 : LongestPause;
            }

            clock.Add(UploadPhase.IdentificationContention, turn);
            LeasedManifest leased = new(name, leaseId);

            lock (_gate)
            {
                _held.Add(leased);
                _renewal ??= time.CreateTimer(_ => RenewInBackground(), null, RenewalInterval, RenewalInterval);
            }

            long loading = clock.Start();
            byte[] content = await operations.ReadAsync(name, options.MaxManifestSize, cancellationToken).ConfigureAwait(false);
            leased.Manifest = Manifest.Read(content, name);
            clock.Add(UploadPhase.IdentificationLoad, loading);
            return leased;
        }

        /// <summary>
        /// Fails the upload when a lease was lost in the background
        /// </summary>
        /// <exception cref="System.ClientModel.ClientResultException">A renewal was refused</exception>
        public void ThrowIfLost() => _lost?.Throw();

        /// <summary>
        /// Renews every lease right before the commits; a lease lost now, or earlier, fails the upload with nothing
        /// committed
        /// </summary>
        /// <exception cref="System.ClientModel.ClientResultException">A renewal was refused</exception>
        public async Task RenewBeforeCommitsAsync()
        {
            await WaitForRenewalAsync().ConfigureAwait(false);
            ThrowIfLost();

            foreach (LeasedManifest leased in Held)
            {
                await operations.RenewLeaseAsync(leased.Name, leased.LeaseId, CancellationToken.None).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Saves every manifest held under its lease, in order, once every commit succeeded, renewing its lease right
        /// before. A renewal or save that fails, e.g. a lost lease, is reported in <see cref="LeasedManifest.Saved"/>, not
        /// thrown: the blobs are committed by then, and the next upload of the document stores them again, duplicates,
        /// never a loss (R7)
        /// </summary>
        public async Task SaveAsync()
        {
            await WaitForRenewalAsync().ConfigureAwait(false);

            foreach (LeasedManifest leased in Held.Where(leased => !leased.Lost))
            {
                try
                {
                    long saving = clock.Start();
                    await operations.RenewLeaseAsync(leased.Name, leased.LeaseId, CancellationToken.None).ConfigureAwait(false);
                    await operations.SaveAsync(leased.Name, leased.LeaseId, leased.Manifest.Write(), CancellationToken.None).ConfigureAwait(false);
                    leased.Saved = true;

                    // only what was saved: a renewal or save that fails is no save (R5)
                    clock.Add(UploadPhase.IdentificationSave, saving);
                }
                catch (Exception)
                {
                    // reported as not saved
                }
            }
        }

        /// <summary>
        /// Stops renewing, then releases every lease still held, saved or not, and passes on every turn taken. A release
        /// that fails is left to expire with its lease (<see cref="ManifestOperations.LeaseDuration"/>): the upload's
        /// outcome does not depend on it
        /// </summary>
        public async Task ReleaseAsync()
        {
            long releasing = clock.Start();

            try
            {
                await ReleaseLeasesAsync().ConfigureAwait(false);
                clock.Add(UploadPhase.IdentificationRelease, releasing);
            }
            finally
            {
                string[] turns;

                lock (_gate)
                {
                    turns = [.. _turns];
                    _turns.Clear();
                }

                foreach (string name in turns)
                {
                    queue.PassTurn(name);
                }
            }
        }

        private async Task ReleaseLeasesAsync()
        {
            ITimer? renewal;

            lock (_gate)
            {
                renewal = _renewal;
                _renewal = null;
            }

            if (renewal is not null)
            {
                await renewal.DisposeAsync().ConfigureAwait(false);
            }

            await WaitForRenewalAsync().ConfigureAwait(false);

            foreach (LeasedManifest leased in Held.Where(leased => !leased.Released))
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

        /// <summary>
        /// The timer's work: renews the held leases unless the last renewal is still running
        /// </summary>
        private void RenewInBackground()
        {
            lock (_gate)
            {
                if (_renewal is not null && _renewing.IsCompleted)
                {
                    _renewing = RenewHeldAsync();
                }
            }
        }

        private async Task RenewHeldAsync()
        {
            foreach (LeasedManifest leased in Held.Where(leased => !leased.Lost))
            {
                try
                {
                    await operations.RenewLeaseAsync(leased.Name, leased.LeaseId, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception exception)
                {
                    leased.Lost = true;
                    _lost ??= ExceptionDispatchInfo.Capture(exception);
                }
            }
        }

        private async Task WaitForRenewalAsync()
        {
            Task renewing;

            lock (_gate)
            {
                renewing = _renewing;
            }

            await renewing.ConfigureAwait(false);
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

        /// <summary>
        /// A renewal was refused: another upload may hold the manifest, so it is not saved
        /// </summary>
        public bool Lost { get; set; }

        public bool Saved { get; set; }

        public bool Released { get; set; }
    }
}
