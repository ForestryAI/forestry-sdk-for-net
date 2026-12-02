using Forestry.Serialization.Observing;
using Forestry.Serialization.Tests.Fixtures;
using Xunit;

namespace Forestry.Serialization.Tests
{
    /// <summary>
    /// Spec 006: the observing contracts that need no document (tasks.md T006, research R69, R71); notifications are
    /// tested through the XML package (C3)
    /// </summary>
    /// <remarks>
    /// Test shells written before any code (C4). For the review gate (T013): <c>Observers</c> and
    /// <c>AsyncObservers</c> are plain lists, changed until the options are read-only, like <c>Converters</c>; the
    /// stop exception derives from <see cref="OperationCanceledException"/> and its default message says why.
    /// </remarks>
    public sealed class ObservingContractTests
    {
        private sealed class NoObserver : IObserver<Telemetry>
        {
            public void OnCompleted() { }

            public void OnError(Exception error) { }

            public void OnNext(Telemetry value) { }
        }

        private sealed class NoAsyncObserver : IAsyncObserver<Telemetry>
        {
            public ValueTask OnCompletedAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

            public ValueTask OnErrorAsync(Exception error, CancellationToken cancellationToken) => ValueTask.CompletedTask;

            public ValueTask OnNextAsync(Telemetry value, CancellationToken cancellationToken) => ValueTask.CompletedTask;
        }

        // T006 - FR-002: factories are added and removed until the options are used
        [Fact]
        public void Observers_BeforeTheOptionsAreUsed_ItShould_AcceptAddsAndRemoves()
        {
            // Arrange
            TestingDeserializeOptions options = new();
            Func<IObserver<Telemetry>?> factory = () => new NoObserver();
            Func<IAsyncObserver<Telemetry>?> asyncFactory = () => new NoAsyncObserver();

            // Act
            options.Observers.Add(factory);
            options.AsyncObservers.Add(asyncFactory);
            options.AsyncObservers.Add(() => null);
            options.AsyncObservers.RemoveAt(1);

            // Assert
            Assert.Equal([factory], options.Observers);
            Assert.Equal([asyncFactory], options.AsyncObservers);
            Assert.False(options.Observers.IsReadOnly);
        }

        // T006 - FR-002: once the options are read-only, both lists refuse changes
        [Fact]
        public void Observers_AfterTheOptionsAreUsed_ItShould_Throw()
        {
            // Arrange
            TestingDeserializeOptions options = new();
            options.Telemetries.Add<Log>();
            options.Observers.Add(() => new NoObserver());
            options.MakeReadOnly();

            // Act + Assert
            Assert.True(options.Observers.IsReadOnly);
            Assert.True(options.AsyncObservers.IsReadOnly);
            Assert.Throws<InvalidOperationException>(() => options.Observers.Add(() => new NoObserver()));
            Assert.Throws<InvalidOperationException>(() => options.Observers.Clear());
            Assert.Throws<InvalidOperationException>(() => options.AsyncObservers.Add(() => new NoAsyncObserver()));
        }

        // T006 - R71: the stop exception is a cancellation that says why
        [Fact]
        public void EnumerationStoppedException_Default_ItShould_BeACancellationSayingWhy()
        {
            // Arrange + Act
            EnumerationStoppedException stopped = new();

            // Assert
            Assert.IsAssignableFrom<OperationCanceledException>(stopped);
            Assert.Contains("before its source was read completely", stopped.Message, StringComparison.Ordinal);
        }
    }
}
