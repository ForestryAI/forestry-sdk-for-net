using System.Diagnostics.Tracing;

namespace Forestry.Raindrop
{
    /// <summary>
    /// Diagnostics: a factory waiting because its creation rate was reached within one time unit
    /// </summary>
    public readonly partial struct Identity
    {
        /// <summary>
        /// The event source's name, written to when a factory waits for the next time unit
        /// </summary>
        public const string CreationRateOverflowEventName = "IdentityCreationRateOverflow";

        /// <summary>
        /// The event counter's name, counting the waits (for dashboards)
        /// </summary>
        public const string IncrementingCreationRateEventCount = "creation-rate-overflow";

        /// <summary>
        /// When the creation rate is reached within one time unit and the factory waits for the next
        /// </summary>
        [EventSource(Name = CreationRateOverflowEventName)]
        internal sealed class CreationRateOverflowEventSource : EventSource
        {
            public static readonly CreationRateOverflowEventSource Log = new();

            private readonly IncrementingEventCounter _overflow;

            private CreationRateOverflowEventSource()
            {
                _overflow = new IncrementingEventCounter(IncrementingCreationRateEventCount, this)
                {
                    DisplayName = "Creation Rate Overflow",
                    DisplayRateTimeScale = TimeSpan.FromSeconds(1)
                };
            }

            /// <summary>
            /// Count a wait and write the node it happened on
            /// </summary>
            [NonEvent]
            public void Overflow(int nodeId)
            {
                _overflow.Increment();

                if (IsEnabled())
                {
                    OverflowNode(nodeId);
                }
            }

            [Event(1, Level = EventLevel.Warning, Message = "Creation rate overflow on node {0}")]
            private void OverflowNode(int nodeId) => WriteEvent(1, nodeId);
        }
    }
}
