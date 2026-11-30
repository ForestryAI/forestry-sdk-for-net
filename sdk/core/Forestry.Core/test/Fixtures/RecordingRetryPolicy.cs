using System.ClientModel.Primitives;

namespace Forestry.Core.Tests.Fixtures
{
    /// <summary>
    /// A <see cref="ForestryRetryPolicy"/> recording each delay it is asked to wait, then waiting through
    /// the base policy (Core spec 001, tasks T007, moved to the US1 shells)
    /// </summary>
    public sealed class RecordingRetryPolicy(
        int maxRetries = 3,
        TimeSpan? maxDelay = null,
        TimeProvider? timeProvider = null) : ForestryRetryPolicy(maxRetries, maxDelay, timeProvider)
    {
        private readonly List<TimeSpan> _delays = [];

        /// <summary>
        /// Every delay waited, in order
        /// </summary>
        public IReadOnlyList<TimeSpan> Delays
        {
            get
            {
                lock (_delays)
                {
                    return [.. _delays];
                }
            }
        }

        protected override void Wait(TimeSpan time, CancellationToken cancellationToken)
        {
            Record(time);
            base.Wait(time, cancellationToken);
        }

        protected override Task WaitAsync(TimeSpan time, CancellationToken cancellationToken)
        {
            Record(time);
            return base.WaitAsync(time, cancellationToken);
        }

        private void Record(TimeSpan time)
        {
            lock (_delays)
            {
                _delays.Add(time);
            }
        }
    }
}
