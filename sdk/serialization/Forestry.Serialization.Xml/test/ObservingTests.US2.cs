using Forestry.Serialization.Observing;
using Forestry.Serialization.Xml.Tests.Fixtures;
using Xunit;

namespace Forestry.Serialization.Xml.Tests
{
    /// <summary>
    /// Spec 006 US2: ends other than completion (tasks.md T018-T023, research R71): every observer hears one error,
    /// with an exception saying why, and never completion
    /// </summary>
    public sealed partial class ObservingTests
    {
        /// <summary>
        /// The first line reads; the second line's number is not a number, so reading fails after one telemetry
        /// </summary>
        private const string BrokenDocument = """
            <Root>
              <Order>
                <OrderNumber>1</OrderNumber>
                <Line>
                  <LineNumber>1</LineNumber>
                </Line>
                <Line>
                  <LineNumber>two</LineNumber>
                </Line>
              </Order>
            </Root>
            """;

        // T018 - US2-1: a document failing part-way: the observer hears the reading exception, the consumer gets it
        [Fact]
        public async Task DeserializeAsync_ForADocumentFailingPartWay_ItShould_TellTheReadingExceptionOnce()
        {
            // Arrange
            ObservingLog log = new();
            RecordingAsyncObserver observer = new("A", log);
            DeserializeXmlOptions options = Options();
            options.AsyncObservers.Add(() => observer);

            // Act
            Exception thrown = await Assert.ThrowsAnyAsync<Exception>(() => ConsumeAsync(BrokenDocument, options, log));

            // Assert
            Assert.Equal(["Line 1"], observer.Record.Telemetries.Select(ObservingLog.Name));
            Exception error = Assert.Single(observer.Record.Errors);
            Assert.Same(thrown, error);
            Assert.Equal(0, observer.Record.Completions);
        }

        // T019 - US2-2: a cancellation: the observer hears the token's OperationCanceledException, not a stop
        [Fact]
        public async Task DeserializeAsync_ForACancellation_ItShould_TellAnOperationCanceledException()
        {
            // Arrange
            ObservingLog log = new();
            RecordingAsyncObserver observer = new("A", log);
            DeserializeXmlOptions options = Options();
            options.AsyncObservers.Add(() => observer);
            using CancellationTokenSource cancellation = new();

            // Act
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            {
                await foreach (Telemetry telemetry in TelemetrySerialization.DeserializeAsync(Utf8(Document), options, cancellation.Token))
                {
                    log.Consumed(telemetry);
                    cancellation.Cancel();
                }
            });

            // Assert
            Exception error = Assert.Single(observer.Record.Errors);
            Assert.IsAssignableFrom<OperationCanceledException>(error);
            Assert.IsNotType<EnumerationStoppedException>(error);
            Assert.Equal(0, observer.Record.Completions);
        }

        // T020 - US2-3: the consumer stops early (break): the observer hears an EnumerationStoppedException
        [Fact]
        public async Task DeserializeAsync_ForABreakAfterTheFirstTelemetry_ItShould_TellAnEnumerationStoppedException()
        {
            // Arrange
            ObservingLog log = new();
            RecordingAsyncObserver observer = new("A", log);
            DeserializeXmlOptions options = Options();
            options.AsyncObservers.Add(() => observer);

            // Act
            await foreach (Telemetry telemetry in TelemetrySerialization.DeserializeAsync(Utf8(Document), options))
            {
                log.Consumed(telemetry);
                break;
            }

            // Assert
            Exception error = Assert.Single(observer.Record.Errors);
            Assert.IsType<EnumerationStoppedException>(error);
            Assert.IsAssignableFrom<OperationCanceledException>(error);
            Assert.Equal(0, observer.Record.Completions);
        }

        // T021 - US2-4: an observer failing stops reading; every observer hears its exception; the consumer gets it
        [Fact]
        public async Task DeserializeAsync_ForAnObserverFailingOnTheSecondTelemetry_ItShould_StopAndTellEveryObserver()
        {
            // Arrange
            ObservingLog log = new();
            RecordingAsyncObserver failing = new("A", log) { ThrowOnTelemetry = 2 };
            RecordingAsyncObserver other = new("B", log);
            DeserializeXmlOptions options = Options();
            options.AsyncObservers.Add(() => failing);
            options.AsyncObservers.Add(() => other);

            // Act
            Exception thrown = await Assert.ThrowsAnyAsync<Exception>(() => ConsumeAsync(Document, options, log));

            // Assert
            Assert.Same(failing.Failure, thrown);
            Assert.Equal(2, failing.Record.Telemetries.Count);
            Assert.Single(other.Record.Telemetries);
            Assert.Same(failing.Failure, Assert.Single(failing.Record.Errors));
            Assert.Same(failing.Failure, Assert.Single(other.Record.Errors));
            Assert.Equal(0, failing.Record.Completions + other.Record.Completions);
            Assert.DoesNotContain("consumer Line 2", log.Entries);
        }

        // T022 - US2-5: after completion, disposing tells nothing more
        [Fact]
        public async Task DisposeAsync_AfterCompletion_ItShould_TellNothingMore()
        {
            // Arrange
            ObservingLog log = new();
            RecordingAsyncObserver observer = new("A", log);
            DeserializeXmlOptions options = Options();
            options.AsyncObservers.Add(() => observer);
            IAsyncEnumerator<Telemetry> telemetries = TelemetrySerialization.DeserializeAsync(Utf8(Document), options).GetAsyncEnumerator();

            while (await telemetries.MoveNextAsync())
            {
            }

            // Act
            await telemetries.DisposeAsync();

            // Assert
            Assert.Equal(1, observer.Record.Ends);
            Assert.Equal(1, observer.Record.Completions);
        }

        // T022 - US2-5: after an error, disposing tells nothing more
        [Fact]
        public async Task DisposeAsync_AfterAnError_ItShould_TellNothingMore()
        {
            // Arrange
            ObservingLog log = new();
            RecordingAsyncObserver observer = new("A", log);
            DeserializeXmlOptions options = Options();
            options.AsyncObservers.Add(() => observer);
            IAsyncEnumerator<Telemetry> telemetries = TelemetrySerialization.DeserializeAsync(Utf8(BrokenDocument), options).GetAsyncEnumerator();
            await Assert.ThrowsAnyAsync<Exception>(async () =>
            {
                while (await telemetries.MoveNextAsync())
                {
                }
            });

            // Act
            await telemetries.DisposeAsync();

            // Assert
            Assert.Equal(1, observer.Record.Ends);
            Assert.Single(observer.Record.Errors);
        }

        // T023 - R71: a factory that throws ends the deserialization before reading; observers already created hear it
        [Fact]
        public async Task DeserializeAsync_ForAFactoryThatThrows_ItShould_FailBeforeReadingAndTellCreatedObservers()
        {
            // Arrange
            ObservingLog log = new();
            RecordingAsyncObserver first = new("A", log);
            InvalidDataException failure = new("Factory failed");
            DeserializeXmlOptions options = Options();
            options.AsyncObservers.Add(() => first);
            options.AsyncObservers.Add(() => throw failure);

            // Act
            Exception thrown = await Assert.ThrowsAnyAsync<Exception>(() => ConsumeAsync(Document, options, log));

            // Assert
            Assert.Same(failure, thrown);
            Assert.Empty(first.Record.Telemetries);
            Assert.Same(failure, Assert.Single(first.Record.Errors));
            Assert.DoesNotContain(log.Entries, entry => entry.StartsWith("consumer", StringComparison.Ordinal));
        }

        // T023 - R71: one observer failing on completion does not stop the others hearing completion
        [Fact]
        public async Task DeserializeAsync_ForAnObserverFailingOnCompletion_ItShould_StillCompleteTheOthersThenThrow()
        {
            // Arrange
            ObservingLog log = new();
            RecordingAsyncObserver failing = new("A", log) { ThrowOnCompleted = true };
            RecordingAsyncObserver other = new("B", log);
            DeserializeXmlOptions options = Options();
            options.AsyncObservers.Add(() => failing);
            options.AsyncObservers.Add(() => other);

            // Act
            Exception thrown = await Assert.ThrowsAnyAsync<Exception>(() => ConsumeAsync(Document, options, log));

            // Assert
            Assert.Same(failing.Failure, thrown);
            Assert.Equal(1, failing.Record.Completions);
            Assert.Equal(1, other.Record.Completions);
            Assert.Equal(1, other.Record.Ends);
        }
    }
}
