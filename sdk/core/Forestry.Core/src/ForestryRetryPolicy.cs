using System.ClientModel.Primitives;
using System.Globalization;

namespace Forestry.Core
{
    /// <summary>
    /// System.ClientModel's <see cref="ClientRetryPolicy"/> with what Forestry's clients need on top of it:
    /// jitter, a maximum delay, and waiting through a <see cref="System.TimeProvider"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The delay before retry <i>n</i> is System.ClientModel's (0.8 seconds doubled per retry), varied by a
    /// random factor between 0.8 and 1.2 when the response has no <c>Retry-After</c>, and never above
    /// <see cref="MaxDelay"/>. System.ClientModel varies nothing and caps nothing.
    /// </para>
    /// <para>
    /// A <c>Retry-After</c> (seconds, or an HTTP date) is waited when it is longer than the computed delay.
    /// When it asks for longer than <see cref="MaxDelay"/>, the call is not retried and ends with that
    /// response: retrying earlier than the resource asked would fail again. A date in the past, or a value
    /// that cannot be read, is ignored.
    /// </para>
    /// <para>
    /// <see cref="ForestryClientPipeline"/> sets this policy when the client's options set none, because
    /// System.ClientModel's <c>ClientRetryPolicy.Default</c> retries without waiting
    /// (<see href="https://github.com/Azure/azure-sdk-for-net/issues/64378">Azure/azure-sdk-for-net#64378</see>).
    /// </para>
    /// </remarks>
    public class ForestryRetryPolicy : ClientRetryPolicy
    {
        private static readonly TimeSpan DefaultMaxDelay = TimeSpan.FromMinutes(1);
        private const double JitterMinimum = 0.8;
        private const double JitterRange = 0.4;

        /// <summary>
        /// Creates a retry policy
        /// </summary>
        /// <param name="maxRetries">How many times a call is retried after its first try; 0 or more</param>
        /// <param name="maxDelay">The longest wait before a retry; more than zero; 1 minute when not given</param>
        /// <param name="timeProvider">The clock waits go through; <see cref="TimeProvider.System"/> when not given</param>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="maxRetries"/> is negative, or <paramref name="maxDelay"/> is zero or negative
        /// </exception>
        public ForestryRetryPolicy(
            int maxRetries = 3,
            TimeSpan? maxDelay = null,
            TimeProvider? timeProvider = null
        ) : base(ValidateMaxRetries(maxRetries))
        {
            MaxDelay = maxDelay ?? DefaultMaxDelay;
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(MaxDelay, TimeSpan.Zero, nameof(maxDelay));
            TimeProvider = timeProvider ?? TimeProvider.System;
        }

        /// <summary>
        /// The longest wait before a retry; a <c>Retry-After</c> asking for longer ends the call
        /// </summary>
        public TimeSpan MaxDelay { get; }

        /// <summary>
        /// The clock waits go through
        /// </summary>
        public TimeProvider TimeProvider { get; }

        /// <summary>
        /// System.ClientModel's decision, except that a <c>Retry-After</c> longer than <see cref="MaxDelay"/>
        /// is not retried
        /// </summary>
        /// <param name="message">The message whose try ended</param>
        /// <param name="exception">The exception the try ended with, if any</param>
        /// <returns>Whether to try again</returns>
        protected override bool ShouldRetry(PipelineMessage message, Exception? exception)
        {
            if (!base.ShouldRetry(message, exception))
            {
                return false;
            }
            return !(TryGetRetryAfter(message.Response, TimeProvider, out TimeSpan retryAfter) && retryAfter > MaxDelay);
        }

        /// <summary>
        /// System.ClientModel's delay, varied by jitter when it is not the resource's <c>Retry-After</c>,
        /// and capped at <see cref="MaxDelay"/>
        /// </summary>
        /// <param name="message">The message to retry</param>
        /// <param name="tryCount">The number of tries so far</param>
        /// <returns>The time to wait before the next try</returns>
        protected override TimeSpan GetNextDelay(PipelineMessage message, int tryCount)
        {
            TimeSpan delay = base.GetNextDelay(message, tryCount);
            bool isRetryAfter =
                TryGetRetryAfter(message.Response, TimeProvider, out TimeSpan retryAfter) &&
                retryAfter > TimeSpan.Zero &&
                (delay - retryAfter).Duration() < TimeSpan.FromMilliseconds(1);
            if (!isRetryAfter)
            {
                delay *= JitterMinimum + (Random.Shared.NextDouble() * JitterRange);
            }
            return delay > MaxDelay ? MaxDelay : delay;
        }

        /// <summary>
        /// Waits through <see cref="TimeProvider"/>, blocking
        /// </summary>
        /// <param name="time">How long to wait</param>
        /// <param name="cancellationToken">Ends the wait, and the call, when cancelled</param>
        protected override void Wait(TimeSpan time, CancellationToken cancellationToken)
        {
            Task.Delay(time, TimeProvider, cancellationToken).GetAwaiter().GetResult();
        }

        /// <summary>
        /// Waits through <see cref="TimeProvider"/>
        /// </summary>
        /// <param name="time">How long to wait</param>
        /// <param name="cancellationToken">Ends the wait, and the call, when cancelled</param>
        /// <returns>A task completing when the time has passed</returns>
        protected override Task WaitAsync(TimeSpan time, CancellationToken cancellationToken)
        {
            return Task.Delay(time, TimeProvider, cancellationToken);
        }

        /// <summary>
        /// Reads a response's <c>Retry-After</c>: seconds, or an HTTP date relative to the clock's now
        /// (a date in the past gives zero)
        /// </summary>
        internal static bool TryGetRetryAfter(PipelineResponse? response, TimeProvider clock, out TimeSpan retryAfter)
        {
            retryAfter = TimeSpan.Zero;
            if (response is null || !response.Headers.TryGetValue("Retry-After", out string? value) || value is null)
            {
                return false;
            }
            value = value.Trim();
            if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int seconds))
            {
                retryAfter = TimeSpan.FromSeconds(seconds);
                return true;
            }
            if (DateTimeOffset.TryParseExact(value, "r", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset date))
            {
                TimeSpan untilDate = date - clock.GetUtcNow();
                retryAfter = untilDate > TimeSpan.Zero ? untilDate : TimeSpan.Zero;
                return true;
            }
            return false;
        }

        private static int ValidateMaxRetries(int maxRetries)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(maxRetries, nameof(maxRetries));
            return maxRetries;
        }
    }
}
