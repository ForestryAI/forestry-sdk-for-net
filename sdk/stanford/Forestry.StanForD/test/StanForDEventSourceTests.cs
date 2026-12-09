using System.Collections.Concurrent;
using System.Diagnostics.Tracing;
using Forestry.StanForD.Diagnostics;
using Xunit;

namespace Forestry.StanForD.Tests
{
    /// <summary>
    /// StanForD spec 003, the tools (#199): warnings are events of the <c>Forestry-StanForD</c> event source, which a
    /// client's logging can listen to (tasks.md T021, FR-019, R30, <c>contracts/diagnostics.md</c>)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6). The event source is declared so the shell compiles; it writes
    /// nothing until T026.
    /// </remarks>
    public sealed class StanForDEventSourceTests
    {
        /// <summary>
        /// Listens to Forestry-StanForD at Warning, as a client would (<c>contracts/diagnostics.md</c>)
        /// </summary>
        private sealed class Listener : EventListener
        {
            public ConcurrentQueue<EventWrittenEventArgs> Written { get; } = new();

            protected override void OnEventSourceCreated(EventSource source)
            {
                if (source.Name == "Forestry-StanForD")
                {
                    EnableEvents(source, EventLevel.Warning);
                }
            }

            protected override void OnEventWritten(EventWrittenEventArgs written) => Written.Enqueue(written);
        }

        // T021 - FR-019: a machine key that is not a GUID, naming the machine only
        [Fact]
        public void MachineKeyNotGuid_ItShould_WriteAWarningNamingTheMachineOnly()
        {
            // Arrange
            using Listener listener = new();

            // Act
            StanForDEventSource.Log.MachineKeyNotGuid("7");

            // Assert
            EventWrittenEventArgs written = Assert.Single(listener.Written, e => e.EventName == "MachineKeyNotGuid");
            Assert.Equal(1, written.EventId);
            Assert.Equal(EventLevel.Warning, written.Level);
            Assert.Equal(["machine"], written.PayloadNames);
            Assert.Equal(["7"], written.Payload);
        }

        // T021 - FR-019: an object without a contract number, naming the machine and the object's key only
        [Fact]
        public void ContractNumberMissing_ItShould_WriteAWarningNamingTheMachineAndTheObjectOnly()
        {
            // Arrange
            using Listener listener = new();

            // Act
            StanForDEventSource.Log.ContractNumberMissing("7", 12);

            // Assert
            EventWrittenEventArgs written = Assert.Single(listener.Written, e => e.EventName == "ContractNumberMissing");
            Assert.Equal(2, written.EventId);
            Assert.Equal(EventLevel.Warning, written.Level);
            Assert.Equal(["machine", "objectKey"], written.PayloadNames);
            Assert.Equal(["7", 12], written.Payload);
        }
    }
}
