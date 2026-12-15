namespace Forestry.ADX
{
    /// <summary>
    /// A phase of an upload, as <see cref="UploadTimings"/> gives them; <c>MetricSerialization</c> is what is left
    /// </summary>
    internal enum UploadPhase
    {
        DocumentWait,
        IdentificationContention,
        IdentificationLoad,
        MetricUploads,
        MetricCommit,
        IdentificationSave,
        IdentificationRelease
    }

    /// <summary>
    /// Adds up the time one upload spends per phase on the client's clock (ADX spec 004, research R5)
    /// </summary>
    internal sealed class UploadClock(TimeProvider time)
    {
        private readonly long _started = time.GetTimestamp();
        private readonly long[] _ticks = new long[Enum.GetValues<UploadPhase>().Length];

        /// <summary>
        /// A timestamp, to give <see cref="Add"/> when the phase ends
        /// </summary>
        public long Start() => time.GetTimestamp();

        /// <summary>
        /// Adds the time since <paramref name="started"/> to <paramref name="phase"/>
        /// </summary>
        public void Add(UploadPhase phase, long started) =>
            Interlocked.Add(ref _ticks[(int)phase], time.GetElapsedTime(started).Ticks);

        /// <summary>
        /// The timings so far: the measured phases, and serialization as the rest since the upload started
        /// </summary>
        public UploadTimings Stop()
        {
            TimeSpan total = time.GetElapsedTime(_started);
            TimeSpan Of(UploadPhase phase) => TimeSpan.FromTicks(Interlocked.Read(ref _ticks[(int)phase]));
            TimeSpan measured = TimeSpan.FromTicks(_ticks.Sum());

            return new UploadTimings
            {
                DocumentWait = Of(UploadPhase.DocumentWait),
                IdentificationContention = Of(UploadPhase.IdentificationContention),
                IdentificationLoad = Of(UploadPhase.IdentificationLoad),
                MetricSerialization = total > measured ? total - measured : TimeSpan.Zero,
                MetricUploads = Of(UploadPhase.MetricUploads),
                MetricCommit = Of(UploadPhase.MetricCommit),
                IdentificationSave = Of(UploadPhase.IdentificationSave),
                IdentificationRelease = Of(UploadPhase.IdentificationRelease)
            };
        }
    }
}
