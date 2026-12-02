using Forestry.Serialization.Observing;
using Forestry.Serialization.Xml.Tests.Fixtures;
using Xunit;

namespace Forestry.Serialization.Xml.Tests
{
    /// <summary>
    /// Spec 006 US1: observe a document asynchronously (tasks.md T007-T012)
    /// </summary>
    public sealed partial class ObservingTests
    {
        // T007 - US1-1: one factory, called once; every telemetry in read order, then completion once
        [Fact]
        public async Task DeserializeAsync_WithOneAsyncObserverFactory_ItShould_TellEveryTelemetryThenCompletion()
        {
            // Arrange
            ObservingLog log = new();
            RecordingAsyncObserver observer = new("A", log);
            CountingFactory<IAsyncObserver<Telemetry>> factory = new(() => observer);
            DeserializeXmlOptions options = Options();
            options.AsyncObservers.Add(factory.Create);

            // Act
            List<Telemetry> consumed = await ConsumeAsync(Document, options, log);

            // Assert
            Assert.Equal(1, factory.Calls);
            Assert.Equal(ReadOrder, observer.Record.Telemetries.Select(ObservingLog.Name));
            Assert.Equal(consumed, observer.Record.Telemetries);
            Assert.Equal(1, observer.Record.Completions);
            Assert.Empty(observer.Record.Errors);
        }

        // T008 - US1-2: the observer hears each telemetry before the consumer gets it
        [Fact]
        public async Task DeserializeAsync_ForEachTelemetry_ItShould_TellTheObserverBeforeTheConsumer()
        {
            // Arrange
            ObservingLog log = new();
            DeserializeXmlOptions options = Options();
            options.AsyncObservers.Add(() => new RecordingAsyncObserver("A", log));

            // Act
            await ConsumeAsync(Document, options, log);

            // Assert
            Assert.Equal(
                [.. ReadOrder.SelectMany(name => new[] { $"A next {name}", $"consumer {name}" }), "A completed"],
                log.Entries);
        }

        // T009 - US1-3: reading waits for the observer's call before reading on
        [Fact]
        public async Task MoveNextAsync_WhileTheObserverWaits_ItShould_NotReadOn()
        {
            // Arrange
            ObservingLog log = new();
            TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
            RecordingAsyncObserver observer = new("A", log) { WaitBeforeTelemetry = release.Task, WaitAtTelemetry = 1 };
            DeserializeXmlOptions options = Options();
            options.AsyncObservers.Add(() => observer);
            await using IAsyncEnumerator<Telemetry> telemetries = TelemetrySerialization.DeserializeAsync(Utf8(Document), options).GetAsyncEnumerator();

            // Act
            ValueTask<bool> first = telemetries.MoveNextAsync();
            await Task.Delay(50);
            bool completedWhileWaiting = first.IsCompleted;
            int heardWhileWaiting = observer.Record.Telemetries.Count;
            release.SetResult();
            bool moved = await first;

            // Assert
            Assert.False(completedWhileWaiting);
            Assert.Equal(0, heardWhileWaiting);
            Assert.True(moved);
            Assert.Equal(["Line 1"], observer.Record.Telemetries.Select(ObservingLog.Name));
        }

        // T010 - US1-4 / FR-007: without observer factories, nothing changes and nothing is wrapped
        [Fact]
        public async Task DeserializeAsync_WithoutObserverFactories_ItShould_NotWrapTheEnumerator()
        {
            // Arrange
            ObservingLog log = new();
            DeserializeXmlOptions options = Options();
            await using IAsyncEnumerator<Telemetry> enumerator = TelemetrySerialization.DeserializeAsync(Utf8(Document), Options()).GetAsyncEnumerator();

            // Act
            List<Telemetry> consumed = await ConsumeAsync(Document, options, log);

            // Assert
            Assert.Equal(ReadOrder, consumed.Select(ObservingLog.Name));
            Assert.DoesNotContain("Observed", enumerator.GetType().Name, StringComparison.Ordinal);
        }

        // T011 - US1-5: completion is told before the MoveNextAsync that returns false completes
        [Fact]
        public async Task MoveNextAsync_AtTheEnd_ItShould_TellCompletionBeforeReturningFalse()
        {
            // Arrange
            ObservingLog log = new();
            RecordingAsyncObserver observer = new("A", log);
            DeserializeXmlOptions options = Options();
            options.AsyncObservers.Add(() => observer);
            await using IAsyncEnumerator<Telemetry> telemetries = TelemetrySerialization.DeserializeAsync(Utf8(Document), options).GetAsyncEnumerator();

            while (await telemetries.MoveNextAsync())
            {
                log.Consumed(telemetries.Current);
            }

            // Act
            log.Add("moved false");

            // Assert
            Assert.Equal(["A completed", "moved false"], log.Entries.TakeLast(2));
        }

        // T012 - edge case: a document with no telemetries is still observed, and completes
        [Fact]
        public async Task DeserializeAsync_ForADocumentWithNoTelemetries_ItShould_TellOnlyCompletion()
        {
            // Arrange
            const string empty = """
                <Root>
                </Root>
                """;
            ObservingLog log = new();
            RecordingAsyncObserver observer = new("A", log);
            DeserializeXmlOptions options = Options();
            options.AsyncObservers.Add(() => observer);

            // Act
            await ConsumeAsync(empty, options, log);

            // Assert
            Assert.Empty(observer.Record.Telemetries);
            Assert.Equal(1, observer.Record.Completions);
        }

        // T012 - edge case: an enumerable created and never enumerated calls no factory
        [Fact]
        public void DeserializeAsync_NeverEnumerated_ItShould_CallNoFactory()
        {
            // Arrange
            CountingFactory<IAsyncObserver<Telemetry>> factory = new(() => new RecordingAsyncObserver("A", new ObservingLog()));
            DeserializeXmlOptions options = Options();
            options.AsyncObservers.Add(factory.Create);

            // Act
            _ = TelemetrySerialization.DeserializeAsync(Utf8(Document), options);

            // Assert
            Assert.Equal(0, factory.Calls);
        }

        // T012 - edge case: a factory returning null leaves that deserialization unobserved by it
        [Fact]
        public async Task DeserializeAsync_ForAFactoryReturningNull_ItShould_ReadAsWithoutIt()
        {
            // Arrange
            ObservingLog log = new();
            DeserializeXmlOptions options = Options();
            options.AsyncObservers.Add(() => null);

            // Act
            List<Telemetry> consumed = await ConsumeAsync(Document, options, log);

            // Assert
            Assert.Equal(ReadOrder, consumed.Select(ObservingLog.Name));
            Assert.Equal(ReadOrder.Select(name => $"consumer {name}"), log.Entries);
        }
    }
}
