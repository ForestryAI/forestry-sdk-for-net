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

        /// <summary>
        /// The document with a first load without an operator; <paramref name="machineUserId"/> tells a test's own
        /// warning from another's
        /// </summary>
        private static string WithoutOperator(string machineUserId) =>
            Fragment.WithValue(
                Fragment.Without(Fragment.Read(Fragment.MinimalForwarding), "Load", "OperatorKey"),
                "Machine", "MachineUserID", machineUserId);

        // T020 - FR-014: the same defaults as Harvesting; what StanForD requires fails when missing
        [Fact]
        public void ForwardingOptions_ByDefault_ItShould_BeHarvestingsAndFailOnMissingRequiredValues()
        {
            // Arrange, Act
            ForwardingOptions options = new();

            // Assert
            Assert.Equal(UnmatchedOccurrence.Fail, options.Unmatched);
            Assert.Equal(PolicyReaction.Ignore, options.MachineKeyNotGuid);
            Assert.Equal(PolicyReaction.Warn, options.ContractNumberMissing);
            Assert.Equal(PolicyReaction.Fail, options.OperatorMissing);
            Assert.Equal(PolicyReaction.Fail, options.LoadNumberMissing);
            Assert.Equal(PolicyReaction.Fail, options.MachineUserIDMissing);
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

        // T020 - FR-013: StanForD requires an operator on every load, so a missing one stops the document; the message
        // names the load and the setting that reads it anyway
        [Fact]
        public void MissingOperator_ByDefault_ItShould_FailNamingTheLoadAndTheSetting()
        {
            // Arrange
            string xml = WithoutOperator("EX-F01");

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Fragment.Deserialize(xml));

            // Assert
            Assert.Contains("Load 4798 has no OperatorKey", exception.Message, StringComparison.Ordinal);
            Assert.Contains("ForwardingOptions.OperatorMissing", exception.Message, StringComparison.Ordinal);
        }

        // T020 - FR-013: overridden, the partial loads come out with operator key 0 and nobody named; Warn warns once for
        // the load, not for each of its two partial loads. The next load keeps its operator
        [Theory]
        [InlineData(PolicyReaction.Warn, "EX-F01-WARN", 1)]
        [InlineData(PolicyReaction.Ignore, "EX-F01-IGNORE", 0)]
        public void MissingOperator_WithoutFail_ItShould_LeaveItEmptyAndWarnIfSet(PolicyReaction reaction, string machineUserId, int warnings)
        {
            // Arrange
            string xml = WithoutOperator(machineUserId);
            using Listener listener = new();

            // Act
            List<PartialLoad> partialLoads = Fragment.PartialLoads(xml, forwarding => forwarding.OperatorMissing = reaction);

            // Assert
            Assert.Equal([0, 0, 4], partialLoads.Select(partialLoad => partialLoad.OperatorKey));
            Assert.Equal(["", "", "EX-OPERATOR"], partialLoads.Select(partialLoad => partialLoad.OperatorUserID));
            Assert.Equal(["", "", "Example forwarding"], partialLoads.Select(partialLoad => partialLoad.OperatorBusinessName));
            Assert.Equal(warnings, listener.Written.Count(written => written.Payload!.Contains(machineUserId)));
        }

        // T020 - FR-013: the same for a load number
        [Fact]
        public void MissingLoadNumber_ItShould_FailByDefaultAndWarnOrIgnoreIfSet()
        {
            // Arrange
            string xml = Fragment.WithValue(
                Fragment.Without(Fragment.Read(Fragment.MinimalForwarding), "Load", "LoadNumber"), "Machine", "MachineUserID", "EX-F01-NUMBER");
            using Listener listener = new();

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Fragment.Deserialize(xml));
            List<PartialLoad> ignored = Fragment.PartialLoads(xml, forwarding => forwarding.LoadNumberMissing = PolicyReaction.Ignore);
            int beforeWarn = listener.Written.Count(written => written.Payload!.Contains("EX-F01-NUMBER"));
            List<PartialLoad> warned = Fragment.PartialLoads(xml, forwarding => forwarding.LoadNumberMissing = PolicyReaction.Warn);

            // Assert
            Assert.Contains("Load 4798 has no LoadNumber", exception.Message, StringComparison.Ordinal);
            Assert.Contains("ForwardingOptions.LoadNumberMissing", exception.Message, StringComparison.Ordinal);
            Assert.Equal([0L, 0L, 2L], ignored.Select(partialLoad => partialLoad.LoadNumber));
            Assert.Equal([0L, 0L, 2L], warned.Select(partialLoad => partialLoad.LoadNumber));
            Assert.Equal(0, beforeWarn);
            Assert.Single(listener.Written, written => written.Payload!.Contains("EX-F01-NUMBER") && written.Payload.Contains("LoadNumber"));
        }

        // T020 - FR-013: the same for the machine's user id, missing or empty; Warn warns once for the document
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void MissingMachineUserID_ItShould_FailByDefaultAndWarnOrIgnoreIfSet(bool writtenEmpty)
        {
            // Arrange
            string document = Fragment.Read(Fragment.MinimalForwarding);
            string xml = writtenEmpty
                ? Fragment.WithValue(document, "Machine", "MachineUserID", string.Empty)
                : Fragment.Without(document, "Machine", "MachineUserID");
            using Listener listener = new();

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Fragment.Deserialize(xml));
            List<PartialLoad> ignored = Fragment.PartialLoads(xml, forwarding => forwarding.MachineUserIDMissing = PolicyReaction.Ignore);
            int beforeWarn = listener.Written.Count(written => written.Payload!.Contains("MachineUserID"));
            List<PartialLoad> warned = Fragment.PartialLoads(xml, forwarding => forwarding.MachineUserIDMissing = PolicyReaction.Warn);

            // Assert
            Assert.Contains("Machine has no MachineUserID", exception.Message, StringComparison.Ordinal);
            Assert.Contains("ForwardingOptions.MachineUserIDMissing", exception.Message, StringComparison.Ordinal);
            Assert.Equal(3, ignored.Count);
            Assert.All([.. ignored, .. warned], partialLoad => Assert.Equal(string.Empty, partialLoad.MachineUserID));
            Assert.Equal(0, beforeWarn);
            Assert.Single(listener.Written, written => written.Payload!.Contains("MachineUserID"));
        }

        // T020 - FR-013, S0: the setting is about a missing operator only; a key the document does not define still fails
        [Fact]
        public void UndefinedOperator_WithMissingIgnored_ItShould_StillFail()
        {
            // Arrange
            string xml = Fragment.WithValue(Fragment.Read(Fragment.MinimalForwarding), "Load", "OperatorKey", "999");

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(
                () => Fragment.Deserialize(xml, forwarding => forwarding.OperatorMissing = PolicyReaction.Ignore));

            // Assert
            Assert.Contains("OperatorKey 999", exception.Message, StringComparison.Ordinal);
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
        /// Keeps the warnings about missing values, as a client's listener would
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
                if (written.EventName is "ContractNumberMissing" or "RequiredValueMissing")
                {
                    Written.Enqueue(written);
                }
            }
        }
    }
}
