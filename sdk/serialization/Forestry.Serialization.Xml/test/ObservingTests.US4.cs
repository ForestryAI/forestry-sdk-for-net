using System.Collections.Concurrent;
using Forestry.Serialization.Observing;
using Forestry.Serialization.Xml.Tests.Fixtures;
using Xunit;

namespace Forestry.Serialization.Xml.Tests
{
    /// <summary>
    /// Spec 006 US4: several observer factories and several documents (tasks.md T034-T038, research R69, R70): each
    /// deserialization gets its own observers, created and told in list order; nothing crosses documents
    /// </summary>
    public sealed partial class ObservingTests
    {
        /// <summary>
        /// A second document, to tell two deserializations apart: order 9 with line 9
        /// </summary>
        private const string OtherDocument = """
            <Root>
              <Order>
                <OrderNumber>9</OrderNumber>
                <Line>
                  <LineNumber>9</LineNumber>
                </Line>
              </Order>
            </Root>
            """;

        // T034 - US4-1: two factories: two observers, told in list order
        [Fact]
        public async Task DeserializeAsync_WithTwoAsyncObserverFactories_ItShould_TellThemInListOrder()
        {
            // Arrange
            ObservingLog log = new();
            DeserializeXmlOptions options = Options();
            options.AsyncObservers.Add(() => new RecordingAsyncObserver("A", log));
            options.AsyncObservers.Add(() => new RecordingAsyncObserver("B", log));

            // Act
            await ConsumeAsync(Document, options, log);

            // Assert
            Assert.Equal(
                [.. ReadOrder.SelectMany(name => new[] { $"A next {name}", $"B next {name}", $"consumer {name}" }), "A completed", "B completed"],
                log.Entries);
        }

        // T035 - US4-2: one options instance, two documents one after the other: new observers each time
        [Fact]
        public async Task DeserializeAsync_ForTwoDocumentsInTurn_ItShould_GiveEachItsOwnObserver()
        {
            // Arrange
            ObservingLog log = new();
            List<RecordingAsyncObserver> created = [];
            DeserializeXmlOptions options = Options();
            options.AsyncObservers.Add(() =>
            {
                RecordingAsyncObserver observer = new($"#{created.Count + 1}", log);
                created.Add(observer);
                return observer;
            });

            // Act
            await ConsumeAsync(Document, options, log);
            await ConsumeAsync(OtherDocument, options, log);

            // Assert
            Assert.Equal(2, created.Count);
            Assert.Equal(ReadOrder, created[0].Record.Telemetries.Select(ObservingLog.Name));
            Assert.Equal(["Line 9", "Order 9"], created[1].Record.Telemetries.Select(ObservingLog.Name));
            Assert.All(created, observer => Assert.Equal(1, observer.Record.Completions));
        }

        // T036 - US4-3: one options instance, two documents at the same time: each observer hears only its own
        [Fact]
        public async Task DeserializeAsync_ForTwoDocumentsAtTheSameTime_ItShould_KeepTheirObserversApart()
        {
            // Arrange
            ObservingLog log = new();
            ConcurrentBag<RecordingAsyncObserver> created = [];
            DeserializeXmlOptions options = Options();
            options.AsyncObservers.Add(() =>
            {
                RecordingAsyncObserver observer = new("A", log);
                created.Add(observer);
                return observer;
            });

            // Act
            await Task.WhenAll(
                Task.Run(() => ConsumeAsync(Document, options, new ObservingLog())),
                Task.Run(() => ConsumeAsync(OtherDocument, options, new ObservingLog())));

            // Assert
            Assert.Equal(2, created.Count);
            Assert.Contains(created, observer => observer.Record.Telemetries.Select(ObservingLog.Name).SequenceEqual(ReadOrder));
            Assert.Contains(created, observer => observer.Record.Telemetries.Select(ObservingLog.Name).SequenceEqual(["Line 9", "Order 9"]));
            Assert.All(created, observer => Assert.Equal(1, observer.Record.Ends));
        }

        // T037 - US4-4: the lists are read-only once the options were used
        [Fact]
        public async Task AsyncObservers_AfterADeserialization_ItShould_RefuseNewFactories()
        {
            // Arrange
            ObservingLog log = new();
            DeserializeXmlOptions options = Options();
            options.AsyncObservers.Add(() => new RecordingAsyncObserver("A", log));
            await ConsumeAsync(Document, options, log);

            // Act + Assert
            Assert.Throws<InvalidOperationException>(() => options.AsyncObservers.Add(() => new RecordingAsyncObserver("B", log)));
            Assert.Throws<InvalidOperationException>(() => options.Observers.Add(() => new RecordingObserver("C", log)));
        }

        // T038 - US4-5: a factory returning null for one document leaves only that one unobserved
        [Fact]
        public async Task DeserializeAsync_ForAFactoryReturningNullForTheFirstDocument_ItShould_ObserveOnlyTheSecond()
        {
            // Arrange
            ObservingLog log = new();
            int calls = 0;
            RecordingAsyncObserver second = new("A", log);
            DeserializeXmlOptions options = Options();
            options.AsyncObservers.Add(() => ++calls == 1 ? null : second);

            // Act
            List<Telemetry> first = await ConsumeAsync(Document, options, new ObservingLog());
            await ConsumeAsync(OtherDocument, options, log);

            // Assert
            Assert.Equal(2, calls);
            Assert.Equal(ReadOrder, first.Select(ObservingLog.Name));
            Assert.Equal(["Line 9", "Order 9"], second.Record.Telemetries.Select(ObservingLog.Name));
            Assert.Equal(1, second.Record.Completions);
        }
    }
}
