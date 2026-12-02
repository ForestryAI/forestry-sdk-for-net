using Forestry.Serialization.Observing;
using Forestry.Serialization.Xml.Tests.Fixtures;
using Xunit;

namespace Forestry.Serialization.Xml.Tests
{
    /// <summary>
    /// Spec 006 US3: observe a document synchronously (tasks.md T028-T030, research R68, R70): the BCL's
    /// <see cref="IObserver{T}"/> from <c>DeserializeOptions.Observers</c>; asynchronous factories refused on the
    /// synchronous path, both kinds told on the asynchronous one
    /// </summary>
    public sealed partial class ObservingTests
    {
        // T028 - US3-1: each telemetry before the consumer, then completion once
        [Fact]
        public void Deserialize_WithOneObserverFactory_ItShould_TellEveryTelemetryBeforeTheConsumerThenCompletion()
        {
            // Arrange
            ObservingLog log = new();
            RecordingObserver observer = new("A", log);
            DeserializeXmlOptions options = Options();
            options.Observers.Add(() => observer);

            // Act
            List<Telemetry> consumed = Consume(Document, options, log);

            // Assert
            Assert.Equal(consumed, observer.Record.Telemetries);
            Assert.Equal(
                [.. ReadOrder.SelectMany(name => new[] { $"A next {name}", $"consumer {name}" }), "A completed"],
                log.Entries);
            Assert.Empty(observer.Record.Errors);
        }

        // T028 - US3-1: a document failing part-way: one error, the reading exception
        [Fact]
        public void Deserialize_ForADocumentFailingPartWay_ItShould_TellTheReadingExceptionOnce()
        {
            // Arrange
            ObservingLog log = new();
            RecordingObserver observer = new("A", log);
            DeserializeXmlOptions options = Options();
            options.Observers.Add(() => observer);

            // Act
            Exception thrown = Assert.ThrowsAny<Exception>(() => Consume(BrokenDocument, options, log));

            // Assert
            Assert.Same(thrown, Assert.Single(observer.Record.Errors));
            Assert.Equal(0, observer.Record.Completions);
        }

        // T028 - US3-1: a break: one error, an EnumerationStoppedException
        [Fact]
        public void Deserialize_ForABreakAfterTheFirstTelemetry_ItShould_TellAnEnumerationStoppedException()
        {
            // Arrange
            ObservingLog log = new();
            RecordingObserver observer = new("A", log);
            DeserializeXmlOptions options = Options();
            options.Observers.Add(() => observer);

            // Act
            foreach (Telemetry telemetry in TelemetrySerialization.Deserialize(Document, options))
            {
                log.Consumed(telemetry);
                break;
            }

            // Assert
            Assert.IsType<EnumerationStoppedException>(Assert.Single(observer.Record.Errors));
            Assert.Equal(0, observer.Record.Completions);
        }

        // T028 - US3-1: an observer failing stops reading; every observer hears its exception
        [Fact]
        public void Deserialize_ForAnObserverFailingOnTheSecondTelemetry_ItShould_StopAndTellEveryObserver()
        {
            // Arrange
            ObservingLog log = new();
            RecordingObserver failing = new("A", log) { ThrowOnTelemetry = 2 };
            RecordingObserver other = new("B", log);
            DeserializeXmlOptions options = Options();
            options.Observers.Add(() => failing);
            options.Observers.Add(() => other);

            // Act
            Exception thrown = Assert.ThrowsAny<Exception>(() => Consume(Document, options, log));

            // Assert
            Assert.Same(failing.Failure, thrown);
            Assert.Same(failing.Failure, Assert.Single(failing.Record.Errors));
            Assert.Same(failing.Failure, Assert.Single(other.Record.Errors));
            Assert.DoesNotContain("consumer Line 2", log.Entries);
        }

        // T029 - US3-2: an asynchronous factory refuses the synchronous path before anything is read
        [Fact]
        public void Deserialize_WithAnAsyncObserverFactory_ItShould_ThrowBeforeReading()
        {
            // Arrange
            ObservingLog log = new();
            RecordingAsyncObserver observer = new("A", log);
            DeserializeXmlOptions options = Options();
            options.AsyncObservers.Add(() => observer);

            // Act
            InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(() => Consume(Document, options, log));

            // Assert
            Assert.Contains("DeserializeAsync", thrown.Message, StringComparison.Ordinal);
            Assert.Empty(log.Entries);
            Assert.Equal(0, observer.Record.Ends);
        }

        // T030 - US3-3: on the asynchronous path, both kinds hear everything, asynchronous observers first
        [Fact]
        public async Task DeserializeAsync_WithAFactoryInEachList_ItShould_TellBothAsynchronousFirst()
        {
            // Arrange
            ObservingLog log = new();
            RecordingAsyncObserver asynchronous = new("A", log);
            RecordingObserver synchronous = new("S", log);
            DeserializeXmlOptions options = Options();
            options.Observers.Add(() => synchronous);
            options.AsyncObservers.Add(() => asynchronous);

            // Act
            List<Telemetry> consumed = await ConsumeAsync(Document, options, log);

            // Assert
            Assert.Equal(consumed, asynchronous.Record.Telemetries);
            Assert.Equal(consumed, synchronous.Record.Telemetries);
            Assert.Equal(1, asynchronous.Record.Completions);
            Assert.Equal(1, synchronous.Record.Completions);
            Assert.Equal(
                [.. ReadOrder.SelectMany(name => new[] { $"A next {name}", $"S next {name}", $"consumer {name}" }), "A completed", "S completed"],
                log.Entries);
        }
    }
}
