namespace Forestry.Raindrop.Tests
{
    /// <summary>
    /// A clock the tests move by hand (Raindrop spec 001, tasks.md T007, research R5): a factory's time comes
    /// from its <see cref="TimeProvider"/>, so tests control the epoch, the lifetime's end, a full counter and
    /// a clock going backwards without waiting on real time
    /// </summary>
    /// <remarks>
    /// Thread-safe: the time is kept as UTC ticks and changed with <see cref="Interlocked"/>.
    /// <see cref="AutoAdvance"/> moves the clock on every read, so long runs (a million identities) move time
    /// without a driver thread.
    /// </remarks>
    public sealed class ManualTimeProvider : TimeProvider
    {
        private long _utcTicks;

        private long _autoAdvanceTicks;

        /// <summary>
        /// A clock standing at <paramref name="utcNow"/>
        /// </summary>
        public ManualTimeProvider(DateTimeOffset utcNow) => _utcTicks = utcNow.UtcTicks;

        /// <summary>
        /// Added to the clock after every read; <see cref="TimeSpan.Zero"/> (the default) keeps it still
        /// </summary>
        public TimeSpan AutoAdvance
        {
            get => TimeSpan.FromTicks(Interlocked.Read(ref _autoAdvanceTicks));
            set => Interlocked.Exchange(ref _autoAdvanceTicks, value.Ticks);
        }

        /// <summary>
        /// The clock's time, then moved by <see cref="AutoAdvance"/>
        /// </summary>
        public override DateTimeOffset GetUtcNow()
        {
            long step = Interlocked.Read(ref _autoAdvanceTicks);
            long ticks = step == 0 ? Interlocked.Read(ref _utcTicks) : Interlocked.Add(ref _utcTicks, step) - step;
            return new DateTimeOffset(ticks, TimeSpan.Zero);
        }

        /// <summary>
        /// Move the clock by <paramref name="delta"/>, backwards when negative
        /// </summary>
        public void Advance(TimeSpan delta) => Interlocked.Add(ref _utcTicks, delta.Ticks);

        /// <summary>
        /// Set the clock to <paramref name="utcNow"/>
        /// </summary>
        public void SetUtcNow(DateTimeOffset utcNow) => Interlocked.Exchange(ref _utcTicks, utcNow.UtcTicks);
    }
}
