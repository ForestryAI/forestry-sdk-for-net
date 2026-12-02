using Forestry.Serialization.Observing;

namespace Forestry.Serialization.Xml.Tests.Fixtures
{
    /// <summary>
    /// One log shared by observers and the consumer, to check the order of calls across them (spec 006 tasks.md T005).
    /// Entries read like <c>A next Line 1</c>, <c>consumer Line 1</c>, <c>A completed</c>,
    /// <c>A error EnumerationStoppedException</c>
    /// </summary>
    public sealed class ObservingLog
    {
        private readonly List<string> _entries = [];

        public IReadOnlyList<string> Entries => _entries;

        public void Add(string entry)
        {
            lock (_entries)
            {
                _entries.Add(entry);
            }
        }

        /// <summary>
        /// How the log names a telemetry: its type and key
        /// </summary>
        public static string Name(Telemetry telemetry) => telemetry switch
        {
            Order order => $"Order {order.OrderNumber}",
            Line line => $"Line {line.LineNumber}",
            _ => telemetry.GetType().Name
        };

        /// <summary>
        /// The consumer received <paramref name="telemetry"/>
        /// </summary>
        public void Consumed(Telemetry telemetry) => Add($"consumer {Name(telemetry)}");
    }

    /// <summary>
    /// What a recording observer heard
    /// </summary>
    public sealed class ObserverRecord
    {
        public List<Telemetry> Telemetries { get; } = [];

        public int Completions { get; set; }

        public List<Exception> Errors { get; } = [];

        /// <summary>
        /// Completions plus errors: exactly one end is expected
        /// </summary>
        public int Ends => Completions + Errors.Count;
    }

    /// <summary>
    /// A synchronous observer (the BCL's <see cref="IObserver{T}"/>) recording what it hears into its record and the
    /// shared log; it can throw on a given telemetry (by its position, from 1) or on completion
    /// </summary>
    public sealed class RecordingObserver(string name, ObservingLog log) : IObserver<Telemetry>
    {
        public ObserverRecord Record { get; } = new();

        public int? ThrowOnTelemetry { get; init; }

        public bool ThrowOnCompleted { get; init; }

        public Exception Failure { get; } = new InvalidDataException("Observer failed");

        public void OnNext(Telemetry value)
        {
            Record.Telemetries.Add(value);
            log.Add($"{name} next {ObservingLog.Name(value)}");

            if (ThrowOnTelemetry == Record.Telemetries.Count)
            {
                throw Failure;
            }
        }

        public void OnCompleted()
        {
            Record.Completions++;
            log.Add($"{name} completed");

            if (ThrowOnCompleted)
            {
                throw Failure;
            }
        }

        public void OnError(Exception error)
        {
            Record.Errors.Add(error);
            log.Add($"{name} error {error.GetType().Name}");
        }
    }

    /// <summary>
    /// An asynchronous observer (<see cref="IAsyncObserver{T}"/>), as <see cref="RecordingObserver"/>; it can also wait
    /// on <see cref="WaitBeforeTelemetry"/> before recording a given telemetry (by its position, from 1)
    /// </summary>
    public sealed class RecordingAsyncObserver(string name, ObservingLog log) : IAsyncObserver<Telemetry>
    {
        public ObserverRecord Record { get; } = new();

        public int? ThrowOnTelemetry { get; init; }

        public bool ThrowOnCompleted { get; init; }

        public Exception Failure { get; } = new InvalidDataException("Observer failed");

        /// <summary>
        /// Awaited in <see cref="OnNextAsync"/> before the telemetry at <see cref="WaitAtTelemetry"/> is recorded
        /// </summary>
        public Task? WaitBeforeTelemetry { get; init; }

        public int WaitAtTelemetry { get; init; } = 1;

        public async ValueTask OnNextAsync(Telemetry value, CancellationToken cancellationToken)
        {
            if (WaitBeforeTelemetry is not null && Record.Telemetries.Count + 1 == WaitAtTelemetry)
            {
                await WaitBeforeTelemetry.ConfigureAwait(false);
            }

            Record.Telemetries.Add(value);
            log.Add($"{name} next {ObservingLog.Name(value)}");

            if (ThrowOnTelemetry == Record.Telemetries.Count)
            {
                throw Failure;
            }
        }

        public ValueTask OnCompletedAsync(CancellationToken cancellationToken)
        {
            Record.Completions++;
            log.Add($"{name} completed");

            return ThrowOnCompleted ? ValueTask.FromException(Failure) : ValueTask.CompletedTask;
        }

        public ValueTask OnErrorAsync(Exception error, CancellationToken cancellationToken)
        {
            Record.Errors.Add(error);
            log.Add($"{name} error {error.GetType().Name}");
            return ValueTask.CompletedTask;
        }
    }
}
