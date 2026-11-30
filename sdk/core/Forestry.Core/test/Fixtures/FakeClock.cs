using Microsoft.Extensions.Time.Testing;

namespace Forestry.Core.Tests.Fixtures
{
    /// <summary>
    /// Drives work that waits on a <see cref="FakeTimeProvider"/>: advances the fake clock in steps until
    /// the work completes, so no test waits out a retry delay in real time (Core spec 001, research R8)
    /// </summary>
    public static class FakeClock
    {
        /// <summary>
        /// The fake time added per step
        /// </summary>
        public static readonly TimeSpan Step = TimeSpan.FromMilliseconds(100);

        /// <summary>
        /// The most fake time a run may take before it is treated as hanging
        /// </summary>
        public static readonly TimeSpan Limit = TimeSpan.FromMinutes(10);

        /// <summary>
        /// Starts the work and advances the clock until it completes; rethrows its exception
        /// </summary>
        public static async Task RunAsync(FakeTimeProvider clock, Func<Task> work)
        {
            Task task = Task.Run(work);
            TimeSpan advanced = TimeSpan.Zero;
            while (!task.IsCompleted)
            {
                if (advanced >= Limit)
                {
                    throw new TimeoutException($"The work did not complete within {Limit} of fake time");
                }
                // Let the work reach its next wait before moving the clock
                await Task.Delay(1);
                clock.Advance(Step);
                advanced += Step;
            }
            await task;
        }
    }
}
