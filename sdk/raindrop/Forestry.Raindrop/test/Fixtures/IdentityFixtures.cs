using System.Diagnostics.Tracing;

namespace Forestry.Raindrop.Tests
{
    /// <summary>
    /// Options and clocks shared by the tests (Raindrop spec 001, tasks.md T008-T018)
    /// </summary>
    internal static class IdentityFixtures
    {
        /// <summary>
        /// The options' default epoch (clarification 1)
        /// </summary>
        public static readonly DateTimeOffset Epoch = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        /// <summary>
        /// A fixed "now" one day after the epoch
        /// </summary>
        public static readonly DateTimeOffset Now = Epoch.AddDays(1);

        /// <summary>
        /// The options' default lifetime: 17 years
        /// </summary>
        public static readonly TimeSpan SeventeenYears = TimeSpan.FromDays(6209);

        /// <summary>
        /// Crockford characters, for checking text
        /// </summary>
        public const string Crockford = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

        /// <summary>
        /// Acceptance scenario US1-1: <c>FOR</c>, <c>-</c>, 12 characters (8 for the suffix), 17 years, 32 per second,
        /// 64 nodes; the suffix's 40 bits hold time (29), node (6) and counter (5) exactly
        /// </summary>
        public static IdentityOptions Sample() => new()
        {
            Prefix = "FOR",
            Separator = '-',
            Length = 12,
            Lifetime = SeventeenYears,
            CreationRate = 32,
            Nodes = 64
        };

        /// <summary>
        /// A clock standing one day after the epoch
        /// </summary>
        public static ManualTimeProvider Clock() => new(Now);
    }

    /// <summary>
    /// Counts the creation-rate overflow events a factory writes while it waits for the next time unit
    /// (US1-4); optionally moves <see cref="Clock"/> on by one second for each, so a waiting factory continues
    /// </summary>
    internal sealed class CreationRateOverflowListener : EventListener
    {
        private int _count;

        public ManualTimeProvider? Clock { get; init; }

        public int Count => Volatile.Read(ref _count);

        protected override void OnEventSourceCreated(EventSource eventSource)
        {
            if (eventSource.Name == Identity.CreationRateOverflowEventName)
            {
                EnableEvents(eventSource, EventLevel.Warning);
            }
        }

        protected override void OnEventWritten(EventWrittenEventArgs arguments)
        {
            if (arguments.EventSource.Name == Identity.CreationRateOverflowEventName)
            {
                Interlocked.Increment(ref _count);
                Clock?.Advance(TimeSpan.FromSeconds(1));
            }
        }
    }
}
