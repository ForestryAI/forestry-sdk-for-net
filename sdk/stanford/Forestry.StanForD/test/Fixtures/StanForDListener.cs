using System.Collections.Concurrent;
using System.Diagnostics.Tracing;
using Xunit;

namespace Forestry.StanForD.Tests.Fixtures
{
    /// <summary>
    /// Listens to <c>Forestry-StanForD</c> at Warning, as a client would (<c>contracts/diagnostics.md</c>)
    /// </summary>
    /// <remarks>
    /// An event source is process-wide, so the test classes counting its events share
    /// <see cref="StanForDEventsCollection"/> and never run at the same time.
    /// </remarks>
    public sealed class StanForDListener : EventListener
    {
        /// <summary>
        /// The events written while listening, in order
        /// </summary>
        public ConcurrentQueue<EventWrittenEventArgs> Written { get; } = new();

        /// <summary>
        /// The events written with the name <paramref name="name"/>
        /// </summary>
        public List<EventWrittenEventArgs> Named(string name) => [.. Written.Where(written => written.EventName == name)];

        /// <inheritdoc/>
        protected override void OnEventSourceCreated(EventSource source)
        {
            if (source.Name == "Forestry-StanForD")
            {
                EnableEvents(source, EventLevel.Warning);
            }
        }

        /// <inheritdoc/>
        protected override void OnEventWritten(EventWrittenEventArgs written) => Written.Enqueue(written);
    }

    /// <summary>
    /// The test classes counting <c>Forestry-StanForD</c> events, run one after another
    /// </summary>
    [CollectionDefinition(Name)]
    public sealed class StanForDEventsCollection
    {
        /// <summary>
        /// The collection's name
        /// </summary>
        public const string Name = "Forestry-StanForD events";
    }
}
