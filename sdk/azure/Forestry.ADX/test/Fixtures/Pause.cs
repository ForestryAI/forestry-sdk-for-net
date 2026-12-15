using Forestry.Serialization;

namespace Forestry.ADX.Tests.Fixtures
{
    /// <summary>
    /// Holds an upload at one of its telemetries until released, as a long document would (ADX spec 004, US1): the
    /// upload keeps its manifest meanwhile
    /// </summary>
    /// <param name="at">The telemetry to stop at, counted from 1; the second by default, once the first has leased the
    /// manifest</param>
    public sealed class Pause(int at = 2) : IDisposable
    {
        private readonly ManualResetEventSlim _released = new();
        private int _observed;
        private volatile bool _reached;

        /// <summary>
        /// Whether the upload has come to the telemetry and is held there
        /// </summary>
        public bool Reached => _reached;

        /// <summary>
        /// The caller's observer to put in the upload's options (<see cref="IdentifiedUploads.CreateOptions"/>)
        /// </summary>
        public void Observe(Telemetry telemetry)
        {
            if (Interlocked.Increment(ref _observed) == at)
            {
                _reached = true;
                _released.Wait(TimeSpan.FromSeconds(30));
            }
        }

        /// <summary>
        /// Waits until the upload is held, failing the test if it never comes
        /// </summary>
        public void WaitUntilReached()
        {
            if (!SpinWait.SpinUntil(() => _reached, TimeSpan.FromSeconds(10)))
            {
                throw new TimeoutException($"The upload never reached telemetry {at}.");
            }
        }

        /// <summary>
        /// Lets the upload go on
        /// </summary>
        public void Release() => _released.Set();

        public void Dispose()
        {
            _released.Set();
            _released.Dispose();
        }
    }
}
