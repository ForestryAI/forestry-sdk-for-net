using System.Collections.Concurrent;
using System.Diagnostics.Tracing;
using Forestry.Serialization.Xml;
using Forestry.StanForD.Forwarding.Tests.Fragments;
using Xunit;

namespace Forestry.StanForD.Forwarding.Tests
{
    /// <summary>
    /// StanForD spec 004, User Story 1: Forwarding's choices, with Harvesting's defaults (tasks.md T020, FR-014, R44).
    /// What <c>Unmatched</c> does to a category is User Story 2's
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6); it compiles once T029 adds the options
    /// </remarks>
    public sealed class ForwardingOptionsTests
    {
        /// <summary>
        /// The document with an object without a contract number; <paramref name="objectKey"/> tells a test's own
        /// warning from another's, since an event source is process-wide
        /// </summary>
        private static string WithoutContract(int objectKey) =>
            Fragment.Without(Fragment.Read(Fragment.MinimalForwarding), "ObjectDefinition", "ContractNumber")
                .Replace("<ObjectKey>182</ObjectKey>", $"<ObjectKey>{objectKey}</ObjectKey>", StringComparison.Ordinal);

        // T020 - FR-014: the same defaults as Harvesting
        [Fact]
        public void ForwardingOptions_ByDefault_ItShould_BeHarvestingsDefaults()
        {
            // Arrange, Act
            ForwardingOptions options = new();

            // Assert
            Assert.Equal(UnmatchedOccurrence.Fail, options.Unmatched);
            Assert.Equal(PolicyReaction.Ignore, options.MachineKeyNotGuid);
            Assert.Equal(PolicyReaction.Warn, options.ContractNumberMissing);
        }

        // T020 - FR-014: by default a machine key that is no GUID is read; Fail stops the document
        [Fact]
        public void MachineKeyThatIsNoGuid_ItShould_BeReadByDefaultAndFailIfSet()
        {
            // Arrange
            string xml = Fragment.WithValue(Fragment.Read(Fragment.MinimalForwarding), "Machine", "MachineKey", "123456789012345678");

            // Act
            List<PartialLoad> read = Fragment.PartialLoads(xml);
            InvalidDataException exception = Assert.Throws<InvalidDataException>(
                () => Fragment.Deserialize(xml, forwarding => forwarding.MachineKeyNotGuid = PolicyReaction.Fail));

            // Assert
            Assert.Equal(3, read.Count);
            Assert.Contains("not a GUID", exception.Message, StringComparison.Ordinal);
        }

        // T020 - FR-014: without a contract number the partial loads still come out, with an empty one; Warn warns once
        [Theory]
        [InlineData(PolicyReaction.Warn, 7001, 1)]
        [InlineData(PolicyReaction.Ignore, 7002, 0)]
        public void MissingContractNumber_ItShould_LeaveItEmptyAndWarnIfSet(PolicyReaction reaction, int objectKey, int warnings)
        {
            // Arrange
            string xml = WithoutContract(objectKey);
            using Listener listener = new();

            // Act
            List<PartialLoad> partialLoads = Fragment.PartialLoads(xml, forwarding => forwarding.ContractNumberMissing = reaction);

            // Assert
            Assert.Equal(3, partialLoads.Count);
            Assert.All(partialLoads, partialLoad => Assert.Equal(string.Empty, partialLoad.OperationalContractNumber));
            Assert.Equal(warnings, listener.Written.Count(written => written.Payload!.Contains(objectKey)));
        }

        // T020 - FR-014: Fail stops the document, naming the object
        [Fact]
        public void MissingContractNumber_WithFail_ItShould_FailNamingTheObject()
        {
            // Arrange
            string xml = WithoutContract(7003);

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(
                () => Fragment.Deserialize(xml, forwarding => forwarding.ContractNumberMissing = PolicyReaction.Fail));

            // Assert
            Assert.Contains("7003", exception.Message, StringComparison.Ordinal);
            Assert.Contains("ContractNumber", exception.Message, StringComparison.Ordinal);
        }

        // T020 - R44: the options have a message already, as after AddHarvesting, which also calls AddStanForD. This
        // project does not reference Harvesting (A1), so AddStanForD stands in for it
        [Fact]
        public void AddForwarding_ToOptionsThatHaveAMessage_ItShould_FailAtOnce()
        {
            // Arrange
            DeserializeXmlOptions options = new DeserializeXmlOptions().AddStanForD();

            // Act
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => options.AddForwarding());

            // Assert
            Assert.Contains("per message", exception.Message, StringComparison.Ordinal);
        }

        /// <summary>
        /// Keeps the warnings about contract numbers, as a client's listener would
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

            protected override void OnEventWritten(EventWrittenEventArgs written)
            {
                if (written.EventName == "ContractNumberMissing")
                {
                    Written.Enqueue(written);
                }
            }
        }
    }
}
