using System.Text;
using Forestry.Serialization.Collecting;
using Forestry.Serialization.Tests.Fixtures;
using Forestry.Serialization.Xml.Tests.Fixtures;
using Xunit;

namespace Forestry.Serialization.Xml.Tests
{
    /// <summary>
    /// Spec 006: the real enumerators end the enumeration, and with it the document's collections (tasks.md T022 for
    /// US1; US2's shells follow here). Here rather than in the core's tests because it reads a document, which needs
    /// a real format reader (C3); it writes with the core tests' string test format, linked into this project
    /// </summary>
    /// <remarks>
    /// Test shells written before any code (C4). For the review gate (T023), the assumed behaviour (research R68):
    /// every telemetry from <c>Deserialize</c> or <c>DeserializeAsync</c> carries its enumeration
    /// (<c>Telemetry.Enumeration</c>); <c>MoveNext</c> returning false completes it, which hands the document's
    /// collections to the handler, through <c>Handle</c> on the synchronous path and <c>HandleAsync</c> on the
    /// asynchronous one.
    /// </remarks>
    public sealed class EnumerationEndTests
    {
        /// <summary>
        /// Two orders with their lines: an order completes after its lines, so the read order is line 1, line 2,
        /// order 1, line 3, order 2
        /// </summary>
        private const string Document = """
            <Root>
              <Order>
                <OrderNumber>1</OrderNumber>
                <Line>
                  <LineNumber>1</LineNumber>
                </Line>
                <Line>
                  <LineNumber>2</LineNumber>
                </Line>
              </Order>
              <Order>
                <OrderNumber>2</OrderNumber>
                <Line>
                  <LineNumber>3</LineNumber>
                </Line>
              </Order>
            </Root>
            """;

        private static DeserializeXmlOptions ReadOptions()
        {
            DeserializeXmlOptions options = new();
            options.Telemetries.Add<Order>();
            options.Telemetries.Add<Line>();
            return options;
        }

        private static TestingSerializeOptions WriteOptions(TelemetryCollectionHandler handler, TelemetryCollectionFactory? factory = null)
        {
            TestingSerializeOptions options = new()
            {
                Collecting = new CollectingOptions { Factory = factory ?? new MemoryTelemetryCollectionFactory(), Handler = handler }
            };
            options.Telemetries.Add<Order>();
            options.Telemetries.Add<Line>();
            return options;
        }

        // T022 - US1: the synchronous enumerator completes the enumeration when the source is read
        [Fact]
        public void Deserialize_ForEachTelemetrySerializedWithCollections_ItShould_HandTheSetAfterTheLoop()
        {
            // Arrange
            RecordingCollectionHandler handler = new();
            TestingSerializeOptions writeOptions = WriteOptions(handler);
            List<Telemetry> read = [];
            int setsDuringTheLoop = -1;

            // Act
            foreach (Telemetry telemetry in TelemetrySerialization.Deserialize(Document, ReadOptions()))
            {
                TelemetrySerialization.Serialize(telemetry, writeOptions);
                read.Add(telemetry);
                setsDuringTheLoop = handler.Sets.Count;
            }

            // Assert
            Assert.Equal(0, setsDuringTheLoop);
            RecordedSet set = Assert.Single(handler.Sets);
            Assert.Equal(nameof(RecordingCollectionHandler.Handle), set.Method);
            Assert.Equal(5, Assert.Single(set.Collections).Count);
            Assert.All(read, telemetry => Assert.Equal(TelemetryEnumerationState.Completed, telemetry.Enumeration!.State));
            Assert.Single(read.Select(telemetry => telemetry.Enumeration).Distinct());
        }

        // T022 - US1: the asynchronous enumerator completes the enumeration when the source is read
        [Fact]
        public async Task DeserializeAsync_ForEachTelemetrySerializedWithCollections_ItShould_HandTheSetAfterTheLoop()
        {
            // Arrange
            RecordingCollectionHandler handler = new();
            TestingSerializeOptions writeOptions = WriteOptions(handler);
            using MemoryStream document = new(Encoding.UTF8.GetBytes(Document));
            List<Telemetry> read = [];
            int setsDuringTheLoop = -1;

            // Act
            await foreach (Telemetry telemetry in TelemetrySerialization.DeserializeAsync(document, ReadOptions()))
            {
                await TelemetrySerialization.SerializeAsync(telemetry, writeOptions);
                read.Add(telemetry);
                setsDuringTheLoop = handler.Sets.Count;
            }

            // Assert
            Assert.Equal(0, setsDuringTheLoop);
            RecordedSet set = Assert.Single(handler.Sets);
            Assert.Equal(nameof(RecordingCollectionHandler.HandleAsync), set.Method);
            Assert.Equal(5, Assert.Single(set.Collections).Count);
            Assert.All(read, telemetry => Assert.Equal(TelemetryEnumerationState.Completed, telemetry.Enumeration!.State));
        }
    }
}
